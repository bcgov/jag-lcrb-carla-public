using System.ServiceModel;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Portal.Integrations.Dataverse.Writes;
using Record = Portal.Platform.Data.Record;

namespace Portal.UnitTests.Dataverse;

public class RecordWritesTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static Record Row(string table = "adoxio_application") =>
        new(table, Guid.NewGuid(), new Dictionary<string, object?> { ["adoxio_name"] = "x" });

    [Fact]
    public async Task Create_needs_a_caller_id() =>
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new Store().Records.CreateAsync(
                new Record("adoxio_application", Guid.Empty, new Dictionary<string, object?>()),
                Token
            )
        );

    [Fact]
    public async Task Repeat_of_a_create_succeeds_when_the_row_exists()
    {
        var store = new Store();
        store.Service.OnCreate = _ => throw Fault(RecordWrites.DuplicateRecord);

        await store.Records.CreateAsync(Row(), Token);

        Assert.Equal(2, store.Service.Calls.Count);
        Assert.IsType<Entity>(store.Service.Calls[0]);
        Assert.Empty(
            Assert.IsType<Microsoft.Xrm.Sdk.Query.ColumnSet>(store.Service.Calls[1]).Columns
        );
    }

    [Fact]
    public async Task Duplicate_fault_without_the_row_is_thrown()
    {
        var store = new Store();
        var duplicate = Fault(RecordWrites.DuplicateRecord);
        store.Service.OnCreate = _ => throw duplicate;
        store.Service.OnRetrieve = (_, _) => throw Fault(RecordWrites.ObjectDoesNotExist);

        var thrown = await Assert.ThrowsAsync<FaultException<OrganizationServiceFault>>(() =>
            store.Records.CreateAsync(Row(), Token)
        );

        Assert.Same(duplicate, thrown);
    }

    [Fact]
    public async Task Other_create_faults_are_thrown()
    {
        var store = new Store();
        store.Service.OnCreate = _ => throw Fault(-1);

        await Assert.ThrowsAsync<FaultException<OrganizationServiceFault>>(() =>
            store.Records.CreateAsync(Row(), Token)
        );
    }

    [Fact]
    public async Task Bulk_create_uses_create_multiple_when_the_table_supports_it()
    {
        var store = new Store();
        store.Service.OnQuery = _ => new EntityCollection([
            new Entity("sdkmessagefilter", Guid.NewGuid()),
        ]);

        await store.Records.CreateManyAsync([Row(), Row()], Token);

        var request = Assert.IsType<CreateMultipleRequest>(store.Service.Calls[1]);
        Assert.Equal(2, request.Targets.Entities.Count);
        Assert.Equal("adoxio_application", request.Targets.EntityName);
    }

    [Fact]
    public async Task Bulk_update_falls_back_to_one_transaction_for_each_batch()
    {
        var store = new Store();
        var rows = Enumerable.Range(0, RecordWrites.BatchSize + 1).Select(_ => Row()).ToList();

        await store.Records.UpdateManyAsync(rows, Token);

        var batches = store.Service.Calls.OfType<ExecuteTransactionRequest>().ToList();
        Assert.Equal(2, batches.Count);
        Assert.Equal(RecordWrites.BatchSize, batches[0].Requests.Count);
        Assert.IsType<UpdateRequest>(batches[1].Requests.Single());
    }

    [Fact]
    public async Task Bulk_support_check_is_cached()
    {
        var store = new Store();

        await store.Records.CreateManyAsync([Row()], Token);
        await store.Records.CreateManyAsync([Row()], Token);

        Assert.Single(store.Service.Calls.OfType<Microsoft.Xrm.Sdk.Query.FetchExpression>());
    }

    [Fact]
    public async Task Bulk_write_of_two_tables_fails() =>
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new Store().Records.CreateManyAsync([Row(), Row("account")], Token)
        );

    private static FaultException<OrganizationServiceFault> Fault(int code) =>
        new(new OrganizationServiceFault { ErrorCode = code }, "fault");
}
