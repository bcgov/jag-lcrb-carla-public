using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using Portal.Integrations.Dataverse.Caching;
using Portal.Integrations.Dataverse.Queries;
using Portal.Integrations.Dataverse.Resilience;
using Portal.Integrations.Dataverse.Writes;
using Portal.Platform.Data;

namespace Portal.Integrations.Dataverse.Repositories;

internal sealed class RecordStore(DataverseCalls calls, ReferenceCache cache, RecordWrites writes)
    : IRecordStore
{
    public async Task<IReadOnlyList<Record>> QueryAsync(
        RecordQuery query,
        CancellationToken cancellationToken
    )
    {
        var fetch = new FetchExpression(FetchXml.From(query));
        var result = await calls.RunAsync(
            "RetrieveMultiple",
            query.Table,
            (service, token) => service.RetrieveMultipleAsync(fetch, token),
            cancellationToken
        );
        // shortcut: one page (up to 5000 rows); add paging when a read needs more.
        if (result.MoreRecords)
        {
            throw new InvalidOperationException(
                $"The read of {query.Table} has more than one page; use Take or a narrower filter"
            );
        }

        return result.Entities.Select(RecordMapping.ToRecord).ToList();
    }

    public Task<IReadOnlyList<Record>> QueryCachedAsync(
        RecordQuery query,
        CancellationToken cancellationToken
    ) =>
        cache.GetAsync(
            $"query:{FetchXml.From(query)}",
            () => QueryAsync(query, CancellationToken.None),
            cancellationToken
        );

    public Task<IReadOnlyList<RecordOption>> GetOptionsAsync(
        string table,
        string column,
        CancellationToken cancellationToken
    ) =>
        cache.GetAsync<IReadOnlyList<RecordOption>>(
            $"options:{table}.{column}",
            async () =>
            {
                var request = new RetrieveAttributeRequest
                {
                    EntityLogicalName = table,
                    LogicalName = column,
                };
                var response = (RetrieveAttributeResponse)
                    await calls.RunAsync(
                        "RetrieveAttribute",
                        table,
                        (service, token) => service.ExecuteAsync(request, token),
                        CancellationToken.None
                    );
                return response.AttributeMetadata is EnumAttributeMetadata choice
                    ? choice
                        .OptionSet.Options.Select(option => new RecordOption(
                            option.Value ?? 0,
                            option.Label?.UserLocalizedLabel?.Label
                                ?? option.Label?.LocalizedLabels.FirstOrDefault()?.Label
                                ?? ""
                        ))
                        .ToList()
                    : throw new InvalidOperationException(
                        $"{table}.{column} is not a choice column"
                    );
            },
            cancellationToken
        );

    public Task CreateAsync(Record record, CancellationToken cancellationToken) =>
        writes.CreateAsync(record, cancellationToken);

    public Task CreateManyAsync(
        IReadOnlyList<Record> records,
        CancellationToken cancellationToken
    ) => writes.CreateManyAsync(records, cancellationToken);

    public Task UpdateManyAsync(
        IReadOnlyList<Record> records,
        CancellationToken cancellationToken
    ) => writes.UpdateManyAsync(records, cancellationToken);
}
