using System.ServiceModel;
using System.Xml.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using Portal.Integrations.Dataverse.Caching;
using Portal.Integrations.Dataverse.Repositories;
using Portal.Integrations.Dataverse.Resilience;
using Portal.Platform.Data;

namespace Portal.Integrations.Dataverse.Writes;

internal sealed class RecordWrites(DataverseCalls calls, ReferenceCache cache)
{
    // Dataverse error code for a create with an ID that already exists.
    internal const int DuplicateRecord = unchecked((int)0x80040237);

    // Dataverse error code for a read of a row that does not exist.
    internal const int ObjectDoesNotExist = unchecked((int)0x80040217);

    // Dataverse limit for one bulk or transaction request.
    internal const int BatchSize = 1000;

    public async Task CreateAsync(Record record, CancellationToken cancellationToken)
    {
        if (record.Id == Guid.Empty)
        {
            throw new ArgumentException("Set the record ID so a repeat is safe", nameof(record));
        }

        try
        {
            await calls.RunAsync(
                "Create",
                record.Table,
                (service, token) => service.CreateAsync(RecordMapping.ToEntity(record), token),
                cancellationToken
            );
        }
        catch (FaultException<OrganizationServiceFault> fault)
            when (fault.Detail.ErrorCode == DuplicateRecord)
        {
            // The same code comes from other unique keys, so only a saved row with this ID is a repeat.
            if (!await ExistsAsync(record, cancellationToken))
            {
                throw;
            }
        }
    }

    private async Task<bool> ExistsAsync(Record record, CancellationToken cancellationToken)
    {
        try
        {
            await calls.RunAsync(
                "Retrieve",
                record.Table,
                (service, token) =>
                    service.RetrieveAsync(record.Table, record.Id, new ColumnSet(), token),
                cancellationToken
            );
            return true;
        }
        catch (FaultException<OrganizationServiceFault> fault)
            when (fault.Detail.ErrorCode == ObjectDoesNotExist)
        {
            return false;
        }
    }

    public Task CreateManyAsync(
        IReadOnlyList<Record> records,
        CancellationToken cancellationToken
    ) =>
        WriteManyAsync(
            "CreateMultiple",
            records,
            targets => new CreateMultipleRequest { Targets = targets },
            entity => new CreateRequest { Target = entity },
            cancellationToken
        );

    public Task UpdateManyAsync(
        IReadOnlyList<Record> records,
        CancellationToken cancellationToken
    ) =>
        WriteManyAsync(
            "UpdateMultiple",
            records,
            targets => new UpdateMultipleRequest { Targets = targets },
            entity => new UpdateRequest { Target = entity },
            cancellationToken
        );

    // shortcut: each batch of 1000 is all or nothing, but earlier batches stay saved if a later one fails.
    private async Task WriteManyAsync(
        string message,
        IReadOnlyList<Record> records,
        Func<EntityCollection, OrganizationRequest> bulk,
        Func<Entity, OrganizationRequest> single,
        CancellationToken cancellationToken
    )
    {
        if (records.Count == 0)
        {
            return;
        }

        var table = records[0].Table;
        if (records.Any(record => record.Table != table))
        {
            throw new ArgumentException("All records must be in one table", nameof(records));
        }

        var useBulk = await SupportsAsync(message, table, cancellationToken);
        foreach (var batch in records.Chunk(BatchSize))
        {
            var entities = batch.Select(RecordMapping.ToEntity).ToList();
            OrganizationRequest request = useBulk
                ? bulk(new EntityCollection(entities) { EntityName = table })
                : new ExecuteTransactionRequest
                {
                    Requests = [.. entities.Select(single)],
                    ReturnResponses = false,
                };
            await calls.RunAsync(
                useBulk ? message : "ExecuteTransaction",
                table,
                (service, token) => service.ExecuteAsync(request, token),
                cancellationToken
            );
        }
    }

    // A table supports a bulk message when Dataverse has a message filter for it.
    private Task<bool> SupportsAsync(
        string message,
        string table,
        CancellationToken cancellationToken
    ) =>
        cache.GetAsync(
            $"message:{message}:{table}",
            async () =>
            {
                var fetch = new XElement(
                    "fetch",
                    new XAttribute("top", 1),
                    new XElement(
                        "entity",
                        new XAttribute("name", "sdkmessagefilter"),
                        new XElement("attribute", new XAttribute("name", "sdkmessagefilterid")),
                        Filter("primaryobjecttypecode", table),
                        new XElement(
                            "link-entity",
                            new XAttribute("name", "sdkmessage"),
                            new XAttribute("from", "sdkmessageid"),
                            new XAttribute("to", "sdkmessageid"),
                            new XAttribute("alias", "message"),
                            Filter("name", message)
                        )
                    )
                ).ToString(SaveOptions.DisableFormatting);
                var result = await calls.RunAsync(
                    "RetrieveMultiple",
                    "sdkmessagefilter",
                    (service, token) =>
                        service.RetrieveMultipleAsync(new FetchExpression(fetch), token),
                    CancellationToken.None
                );
                return result.Entities.Count > 0;
            },
            cancellationToken
        );

    private static XElement Filter(string column, string value) =>
        new(
            "filter",
            new XElement(
                "condition",
                new XAttribute("attribute", column),
                new XAttribute("operator", "eq"),
                new XAttribute("value", value)
            )
        );
}
