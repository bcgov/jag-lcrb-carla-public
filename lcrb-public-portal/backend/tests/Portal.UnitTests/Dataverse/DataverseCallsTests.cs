using System.ServiceModel;
using Microsoft.Extensions.Logging;
using Microsoft.Xrm.Sdk;
using Portal.Integrations.Dataverse;
using Portal.Integrations.Dataverse.Resilience;
using Portal.Platform.Data;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Serilog.Formatting.Compact;
using Record = Portal.Platform.Data.Record;

namespace Portal.UnitTests.Dataverse;

public class DataverseCallsTests
{
    private const string Secret = "Jane Doe";

    private static readonly Guid Id = Guid.Parse("99999999-8888-7777-6666-555555555555");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_call_logs_dependency_operation_table_and_time()
    {
        var logger = new ListLogger<DataverseCalls>();
        var store = new Store(logger: logger);

        await store.Records.QueryAsync(Query(), Token);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(
            "Outbound {Dependency} {Operation} {Table} responded in {ElapsedMs:0.0} ms",
            entry.Values["{OriginalFormat}"]
        );
        Assert.Equal("dataverse", entry.Values["Dependency"]);
        Assert.Equal("RetrieveMultiple", entry.Values["Operation"]);
        Assert.Equal("adoxio_licences", entry.Values["Table"]);
        Assert.IsType<double>(entry.Values["ElapsedMs"]);
    }

    [Fact]
    public async Task Failed_call_logs_error_type_and_rethrows()
    {
        var logger = new ListLogger<DataverseCalls>();
        var store = new Store(logger: logger);
        store.Service.OnQuery = _ =>
            throw new FaultException<OrganizationServiceFault>(
                new OrganizationServiceFault(),
                Secret
            );

        await Assert.ThrowsAsync<FaultException<OrganizationServiceFault>>(() =>
            store.Records.QueryAsync(Query(), Token)
        );

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("OrganizationServiceFault", entry.Values["ErrorType"]);
    }

    [Fact]
    public async Task Failed_connection_logs_the_shared_warning_line()
    {
        var logger = new ListLogger<DataverseCalls>();
        var calls = new DataverseCalls(
            new DataverseConnection(() => throw new TimeoutException(), new ManualTime()),
            logger
        );

        await Assert.ThrowsAsync<TimeoutException>(() =>
            calls.RunAsync(
                "RetrieveMultiple",
                "adoxio_licences",
                (_, _) => Task.FromResult(0),
                Token
            )
        );

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("dataverse", entry.Values["Dependency"]);
        Assert.Equal("RetrieveMultiple", entry.Values["Operation"]);
        Assert.Equal("adoxio_licences", entry.Values["Table"]);
        Assert.Equal(nameof(TimeoutException), entry.Values["ErrorType"]);
        Assert.IsType<double>(entry.Values["ElapsedMs"]);
    }

    [Fact]
    public async Task Json_log_line_has_the_shared_fields_and_no_ids_or_values()
    {
        var events = new List<LogEvent>();
        using var serilog = new Serilog.LoggerConfiguration()
            .WriteTo.Sink(new ListSink(events))
            .CreateLogger();
        using var factory = new SerilogLoggerFactory(serilog);
        var store = new Store(logger: factory.CreateLogger<DataverseCalls>());
        store.Service.OnQuery = _ =>
            throw new FaultException<OrganizationServiceFault>(
                new OrganizationServiceFault(),
                Secret
            );

        await Store_query_ignoring_failure(store);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            store.Records.CreateAsync(
                new Record("contact", Guid.Empty, new Dictionary<string, object?>()),
                Token
            )
        );

        var output = new StringWriter();
        var formatter = new RenderedCompactJsonFormatter();
        foreach (var logEvent in events)
        {
            formatter.Format(logEvent, output);
        }

        var json = output.ToString();
        Assert.Contains("\"Dependency\":\"dataverse\"", json);
        Assert.Contains("\"Operation\":\"RetrieveMultiple\"", json);
        Assert.Contains("\"Table\":\"adoxio_licences\"", json);
        Assert.Contains("\"ElapsedMs\":", json);
        Assert.Contains("\"ErrorType\":\"OrganizationServiceFault\"", json);
        Assert.DoesNotContain(Id.ToString(), json);
        Assert.DoesNotContain(Secret, json);
    }

    private static async Task Store_query_ignoring_failure(Store store)
    {
        try
        {
            await store.Records.QueryAsync(Query(), Token);
        }
        catch (FaultException<OrganizationServiceFault>) { }
    }

    private static RecordQuery Query() =>
        new RecordQuery("adoxio_licences", "adoxio_name")
            .Where("adoxio_licencee", Condition.Equal, Id)
            .Where("adoxio_name", Condition.Equal, Secret);

    private sealed class ListSink(List<LogEvent> events) : Serilog.Core.ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Add(logEvent);
    }
}
