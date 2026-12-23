using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portal.Platform.Http;
using Portal.SharedKernel;
using Serilog.Core;
using Serilog.Events;

namespace Portal.IntegrationTests.Http;

public class ErrorResponseTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Header = "X-Correlation-Id";

    public static TheoryData<string, string, string, int> Errors
    {
        get
        {
            var data = new TheoryData<string, string, string, int>();
            foreach (var environment in new[] { "Development", "Production" })
            {
                foreach (var accept in new[] { "application/json", "text/html" })
                {
                    data.Add(environment, accept, "/no-such-path", 404);
                    data.Add(environment, accept, "/test/crash", 500);
                    data.Add(environment, accept, "/test/post-only", 405);
                    data.Add(environment, accept, "/test/conflict", 409);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Errors))]
    public async Task Errors_are_problem_details(
        string environment,
        string accept,
        string path,
        int status
    )
    {
        var (client, _) = Start(environment);
        client.DefaultRequestHeaders.Accept.ParseAdd(accept);

        var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        var text = await AssertProblem(response, status);
        Assert.DoesNotContain("secret", text);
        Assert.DoesNotContain("traceId", text);
        AssertSecurityHeaders(response);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Invalid_json_is_a_400(string environment)
    {
        var (client, _) = Start(environment);

        var response = await client.PostAsync(
            "/test/post-only",
            new StringContent("{bad", Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken
        );

        await AssertProblem(response, 400);
    }

    [Fact]
    public async Task Validation_error_lists_the_fields()
    {
        var (client, _) = Start();

        var response = await client.GetAsync(
            "/test/invalid",
            TestContext.Current.CancellationToken
        );

        using var body = JsonDocument.Parse(await AssertProblem(response, 400));
        Assert.Equal(
            "Enter a name.",
            body.RootElement.GetProperty("errors").GetProperty("name")[0].GetString()
        );
    }

    [Fact]
    public async Task Valid_caller_id_is_in_the_header_the_body_and_the_log()
    {
        var (client, sink) = Start();
        client.DefaultRequestHeaders.Add(Header, "web-123_A");

        var response = await client.GetAsync("/test/crash", TestContext.Current.CancellationToken);

        Assert.Equal("web-123_A", CorrelationId(response));
        await AssertProblem(response, 500);
        var line = await Exceptions(sink);
        Assert.Contains("ElapsedMs", line.Properties.Keys);
        Assert.Equal("web-123_A", (line.Properties["CorrelationId"] as ScalarValue)?.Value);
    }

    [Theory]
    [InlineData("person@example.com")]
    [InlineData("two words")]
    public async Task Unsafe_caller_id_is_replaced(string id)
    {
        var (client, _) = Start();
        client.DefaultRequestHeaders.TryAddWithoutValidation(Header, id);

        var response = await client.GetAsync(
            "/no-such-path",
            TestContext.Current.CancellationToken
        );

        Assert.True(Guid.TryParse(CorrelationId(response), out _));
    }

    [Fact]
    public async Task Success_has_an_id_and_the_security_headers()
    {
        var (client, _) = Start();

        var first = await client.GetAsync("/test/ok", TestContext.Current.CancellationToken);
        var second = await client.GetAsync("/test/ok", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.NotEqual(CorrelationId(first), CorrelationId(second));
        AssertSecurityHeaders(first);
    }

    [Fact]
    public async Task Endpoint_can_set_its_own_cache_control()
    {
        var (client, _) = Start();

        var response = await client.GetAsync("/test/cached", TestContext.Current.CancellationToken);

        Assert.Equal("max-age=60", response.Headers.CacheControl?.ToString());
    }

    private static async Task<string> AssertProblem(HttpResponseMessage response, int status)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(
            new MediaTypeHeaderValue("application/problem+json"),
            response.Content.Headers.ContentType
        );
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var body = JsonDocument.Parse(text);
        Assert.Equal(status, body.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("type").GetString()));
        Assert.Equal(
            CorrelationId(response),
            body.RootElement.GetProperty("correlationId").GetString()
        );
        return text;
    }

    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal(
            "default-src 'none'; frame-ancestors 'none'",
            response.Headers.GetValues("Content-Security-Policy").Single()
        );
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    private static string CorrelationId(HttpResponseMessage response) =>
        response.Headers.GetValues(Header).Single();

    // The request line is written after the response, so wait briefly, then require one line only.
    private static async Task<LogEvent> Exceptions(CaptureSink sink)
    {
        for (var attempt = 0; attempt < 50 && sink.Exceptions.IsEmpty; attempt++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        return Assert.Single(sink.Exceptions);
    }

    private (HttpClient Client, CaptureSink Sink) Start(string environment = "Production")
    {
        var sink = new CaptureSink();
        var client = factory
            .WithWebHostBuilder(host =>
                host.UseEnvironment(environment)
                    .ConfigureServices(services =>
                    {
                        services.AddSingleton<ILogEventSink>(sink);
                        services.AddSingleton<IStartupFilter>(new TestEndpoints());
                    })
            )
            .CreateClient();
        return (client, sink);
    }

    // Adds endpoints behind the real middleware, for requests that match no real route.
    private sealed class TestEndpoints : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                next(app);
                app.UseRouting();
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapGet("/test/ok", () => "ok");
                    endpoints.MapGet("/test/cached", (HttpResponse response) =>
                    {
                        response.Headers.CacheControl = "max-age=60";
                        return "ok";
                    });
                    endpoints.MapGet("/test/crash", Crash);
                    endpoints.MapPost("/test/post-only", (Body body) => body.Name);
                    endpoints.MapGet("/test/conflict", () =>
                        Error.Conflict("Already submitted.").ToProblem()
                    );
                    endpoints.MapGet("/test/invalid", () =>
                        Error
                            .Validation(
                                new Dictionary<string, string[]> { ["name"] = ["Enter a name."] }
                            )
                            .ToProblem()
                    );
                });
            };

        private static string Crash() => throw new InvalidOperationException("secret detail");
    }

    private sealed record Body(string Name);

    private sealed class CaptureSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Exceptions { get; } = new();

        public void Emit(LogEvent logEvent)
        {
            if (logEvent.Exception is not null)
            {
                Exceptions.Enqueue(logEvent);
            }
        }
    }
}
