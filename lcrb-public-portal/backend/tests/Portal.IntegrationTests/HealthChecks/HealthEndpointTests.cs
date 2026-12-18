using System.Net;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Portal.IntegrationTests.HealthChecks;

public class HealthEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("/healthz", true)]
    [InlineData("/healthz/ready", true)]
    [InlineData("/healthz/live", false)]
    [InlineData("/hc/ready", true)]
    [InlineData("/hc/live", false)]
    public async Task Healthy_service_returns_200_with_json_report(string path, bool runsSelfCheck)
    {
        var (status, body) = await Get(WithoutDataverseCheck().CreateClient(), path);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
        Assert.True(TimeSpan.TryParse(body.GetProperty("totalDuration").GetString(), out _));
        var entries = body.GetProperty("entries");
        Assert.Equal(runsSelfCheck, entries.TryGetProperty("self", out var self));
        if (runsSelfCheck)
        {
            Assert.Equal("Healthy", self.GetProperty("status").GetString());
        }
    }

    [Fact]
    public async Task Self_check_reports_the_build_version()
    {
        var (_, body) = await Get(factory.CreateClient(), "/healthz");
        var expected = typeof(Program)
            .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion.Split('+')[0];

        var version = body.GetProperty("entries")
            .GetProperty("self")
            .GetProperty("data")
            .GetProperty("version")
            .GetString();

        Assert.False(string.IsNullOrEmpty(version));
        Assert.Equal(expected, version);
    }

    [Fact]
    public async Task Failing_ready_check_returns_503_while_live_stays_200()
    {
        var client = WithoutDataverseCheck()
            .WithWebHostBuilder(host =>
                host.ConfigureServices(services =>
                    services
                        .AddHealthChecks()
                        .AddCheck("failing", () => HealthCheckResult.Unhealthy("down"), ["ready"])
                )
            )
            .CreateClient();

        var (readyStatus, ready) = await Get(client, "/healthz/ready");
        var (allStatus, _) = await Get(client, "/healthz");
        var (liveStatus, _) = await Get(client, "/healthz/live");
        var (legacyReadyStatus, _) = await Get(client, "/hc/ready");
        var (legacyLiveStatus, _) = await Get(client, "/hc/live");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, legacyReadyStatus);
        Assert.Equal(HttpStatusCode.OK, legacyLiveStatus);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, readyStatus);
        Assert.Equal("Unhealthy", ready.GetProperty("status").GetString());
        Assert.Equal(
            "down",
            ready
                .GetProperty("entries")
                .GetProperty("failing")
                .GetProperty("description")
                .GetString()
        );
        Assert.Equal(HttpStatusCode.ServiceUnavailable, allStatus);
        Assert.Equal(HttpStatusCode.OK, liveStatus);
    }

    [Fact]
    public async Task Dataverse_without_settings_is_degraded_and_still_ready()
    {
        Assert.SkipWhen(
            Environment.GetEnvironmentVariable("DYNAMICS_APP_REG_CLIENT_ID") is not null,
            "Dataverse settings are set"
        );

        var (status, body) = await Get(factory.CreateClient(), "/healthz/ready");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Degraded", body.GetProperty("status").GetString());
        var dataverse = body.GetProperty("entries").GetProperty("dataverse");
        Assert.Equal("Degraded", dataverse.GetProperty("status").GetString());
        Assert.Equal(
            "Dataverse is not configured",
            dataverse.GetProperty("description").GetString()
        );
    }

    // Keeps these checks free of the Dataverse settings of the machine.
    private WebApplicationFactory<Program> WithoutDataverseCheck() =>
        factory.WithWebHostBuilder(host =>
            host.ConfigureServices(services =>
                services.Configure<HealthCheckServiceOptions>(options =>
                {
                    foreach (
                        var check in options
                            .Registrations.Where(check => check.Name == "dataverse")
                            .ToList()
                    )
                    {
                        options.Registrations.Remove(check);
                    }
                })
            )
        );

    private static async Task<(HttpStatusCode Status, JsonElement Body)> Get(
        HttpClient client,
        string path
    )
    {
        var token = TestContext.Current.CancellationToken;
        var response = await client.GetAsync(path, token);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        return (response.StatusCode, document.RootElement.Clone());
    }
}
