using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Portal.Integrations.Dataverse;

namespace Portal.UnitTests.Dataverse;

public class DataverseSetupTests
{
    [Theory]
    [InlineData(0, 3, 2)]
    [InlineData(60, 11, 2)]
    [InlineData(60, 3, 0)]
    public void Out_of_range_settings_fail_validation(int cacheMinutes, int maxRetries, int delay)
    {
        var options = new DataverseOptions
        {
            CacheMinutes = cacheMinutes,
            MaxRetries = maxRetries,
            RetryDelaySeconds = delay,
        };

        Assert.False(
            Validator.TryValidateObject(options, new ValidationContext(options), null, true)
        );
    }

    [Fact]
    public async Task Missing_settings_report_degraded() =>
        Assert.Equal(HealthStatus.Degraded, await Check(Connection([])));

    [Fact]
    public async Task Working_client_reports_healthy() =>
        Assert.Equal(
            HealthStatus.Healthy,
            await Check(new DataverseConnection(new FakeOrganizationService()))
        );

    [Fact]
    public async Task Client_that_cannot_start_reports_unhealthy_without_the_settings()
    {
        var connection = Connection(
            new()
            {
                ["DYNAMICS_NATIVE_ODATA_URI"] = "not a url",
                ["DYNAMICS_AAD_TENANT_ID"] = "tenant",
                ["DYNAMICS_APP_REG_CLIENT_ID"] = "client",
                ["DYNAMICS_APP_REG_CLIENT_KEY"] = "secret-value",
            }
        );

        var result = await new DataverseHealthCheck(connection).CheckHealthAsync(
            new HealthCheckContext(),
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.DoesNotContain("secret-value", result.Description);
        Assert.Throws<UriFormatException>(() => connection.Service);
    }

    private static DataverseConnection Connection(Dictionary<string, string?> settings) =>
        new(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            Options.Create(new DataverseOptions()),
            TimeProvider.System
        );

    private static async Task<HealthStatus> Check(DataverseConnection connection) =>
        (
            await new DataverseHealthCheck(connection).CheckHealthAsync(
                new HealthCheckContext(),
                TestContext.Current.CancellationToken
            )
        ).Status;
}
