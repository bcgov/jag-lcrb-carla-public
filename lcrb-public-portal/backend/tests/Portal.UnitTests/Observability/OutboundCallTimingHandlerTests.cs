using System.Net;
using Microsoft.Extensions.Logging;
using Portal.Platform.Observability;

namespace Portal.UnitTests.Observability;

public class OutboundCallTimingHandlerTests
{
    private const string Url =
        "https://org.example.dynamics.com/api/data/v9.2/contacts(42)?$filter=email";

    [Fact]
    public async Task Logs_dependency_method_host_status_and_time_without_path_or_query()
    {
        var logger = new ListLogger();
        using var client = Client(logger, _ => new HttpResponseMessage(HttpStatusCode.OK));

        await client.GetAsync(Url, TestContext.Current.CancellationToken);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal("Dataverse", entry.Values["Dependency"]);
        Assert.Equal("GET", entry.Values["Method"]);
        Assert.Equal("org.example.dynamics.com", entry.Values["Host"]);
        Assert.Equal(200, entry.Values["StatusCode"]);
        Assert.IsType<double>(entry.Values["ElapsedMs"]);
        AssertNoPathOrQuery(entry);
    }

    [Fact]
    public async Task Logs_failure_type_and_rethrows()
    {
        var logger = new ListLogger();
        using var client = Client(logger, _ => throw new HttpRequestException(Url));

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetAsync(Url, TestContext.Current.CancellationToken)
        );

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(nameof(HttpRequestException), entry.Values["ErrorType"]);
        AssertNoPathOrQuery(entry);
    }

    private static void AssertNoPathOrQuery(Entry entry)
    {
        var text = entry.Message + string.Join(",", entry.Values.Values);
        Assert.DoesNotContain("contacts", text);
        Assert.DoesNotContain("filter", text);
    }

    private static HttpClient Client(
        ListLogger logger,
        Func<HttpRequestMessage, HttpResponseMessage> reply
    ) => new(new OutboundCallTimingHandler("Dataverse", logger) { InnerHandler = new Fake(reply) });

    private sealed class Fake(Func<HttpRequestMessage, HttpResponseMessage> reply)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(reply(request));
    }

    private sealed record Entry(LogLevel Level, string Message, Dictionary<string, object?> Values);

    private sealed class ListLogger : ILogger<OutboundCallTimingHandler>
    {
        public List<Entry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            var values = (state as IEnumerable<KeyValuePair<string, object?>>)?.ToDictionary()
                ?? [];
            Entries.Add(new Entry(logLevel, formatter(state, exception), values));
        }
    }
}
