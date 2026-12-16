using System.Collections.Concurrent;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Portal.IntegrationTests.Observability;

public class RequestLoggingTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Request_writes_one_line_with_correlation_id_endpoint_and_time()
    {
        var (client, sink) = Start();

        await client.GetAsync("/healthz", TestContext.Current.CancellationToken);

        var line = await RequestLine(sink, "/healthz");
        Assert.Equal(LogEventLevel.Debug, line.Level);
        Assert.Equal("GET", Scalar(line, "RequestMethod"));
        Assert.Equal(200, Scalar(line, "StatusCode"));
        Assert.IsType<double>(Scalar(line, "ElapsedMs"));
        Assert.False(string.IsNullOrEmpty(Scalar(line, "CorrelationId") as string));
        Assert.True(line.Properties.ContainsKey("UserId"));
        Assert.Null(Scalar(line, "UserId"));
        Assert.False(line.Properties.ContainsKey("RequestPath"));
    }

    [Fact]
    public async Task Logs_hold_no_query_header_or_raw_path_values()
    {
        var (client, sink) = Start();
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/no-such-route/secret-id?email=secret-person@example.com"
        );
        request.Headers.Add("X-Test", "secret-header");

        await client.SendAsync(request, TestContext.Current.CancellationToken);

        var line = await RequestLine(sink, null);
        Assert.Equal(LogEventLevel.Information, line.Level);
        Assert.Equal(404, Scalar(line, "StatusCode"));
        foreach (var logEvent in sink.Events)
        {
            var text = logEvent.RenderMessage() + string.Join(",", logEvent.Properties.Values);
            Assert.DoesNotContain("secret", text);
        }
    }

    private (HttpClient Client, CaptureSink Sink) Start()
    {
        var sink = new CaptureSink();
        var client = factory
            .WithWebHostBuilder(host =>
            {
                host.UseSetting("Serilog:MinimumLevel:Default", "Debug");
                host.ConfigureServices(services => services.AddSingleton<ILogEventSink>(sink));
            })
            .CreateClient();
        return (client, sink);
    }

    // The request line is written after the response, so wait for it briefly.
    private static async Task<LogEvent> RequestLine(CaptureSink sink, string? endpoint)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var line = sink.Events.FirstOrDefault(logEvent =>
                logEvent.Properties.ContainsKey("ElapsedMs")
                && Equals(Scalar(logEvent, "Endpoint"), endpoint)
            );
            if (line is not null)
            {
                return line;
            }

            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        throw new Xunit.Sdk.XunitException("No request log line was written.");
    }

    private static object? Scalar(LogEvent logEvent, string name) =>
        logEvent.Properties.TryGetValue(name, out var value) ? (value as ScalarValue)?.Value : null;

    private sealed class CaptureSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
