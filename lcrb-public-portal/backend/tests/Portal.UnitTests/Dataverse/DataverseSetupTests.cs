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

    [Fact]
    public void Each_variable_fills_its_own_field()
    {
        var options = Read(Complete());

        Assert.Equal("https://org.example", options.Url);
        Assert.Equal("tenant", options.TenantId);
        Assert.Equal("client", options.ClientId);
        Assert.Equal("secret-value", options.ClientKey);
        Assert.True(options.IsConfigured);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Second_url_name_is_used_when_the_first_is_empty(string? first)
    {
        var settings = Complete();
        settings["DYNAMICS_NATIVE_ODATA_URI"] = first;
        settings["DYNAMICS_ODATA_URI"] = "https://second.example";

        Assert.Equal("https://second.example", Read(settings).Url);
        Assert.True(CheckSettings(settings, "Test").Succeeded);
    }

    [Fact]
    public void Complete_settings_pass_with_a_tier() =>
        Assert.True(CheckSettings(Complete(), "Test").Succeeded);

    [Fact]
    public void Missing_settings_pass_without_a_tier() =>
        Assert.True(CheckSettings([], null).Succeeded);

    [Fact]
    public void One_message_names_every_missing_setting_and_no_value()
    {
        var settings = Complete();
        settings["DYNAMICS_NATIVE_ODATA_URI"] = null;
        settings["DYNAMICS_AAD_TENANT_ID"] = " ";

        Assert.Equal(
            "Missing required settings: DYNAMICS_NATIVE_ODATA_URI (or DYNAMICS_ODATA_URI), DYNAMICS_AAD_TENANT_ID",
            CheckSettings(settings, "Test").FailureMessage
        );
    }

    [Theory]
    [InlineData("DYNAMICS_NATIVE_ODATA_URI")]
    [InlineData("DYNAMICS_AAD_TENANT_ID")]
    [InlineData("DYNAMICS_APP_REG_CLIENT_ID")]
    [InlineData("DYNAMICS_APP_REG_CLIENT_KEY")]
    public void Each_connection_setting_is_required_with_a_tier(string name)
    {
        var settings = Complete();
        settings.Remove(name);

        Assert.Contains(name, CheckSettings(settings, "Test").FailureMessage);
    }

    [Theory]
    [InlineData("not a url")]
    [InlineData("http://org.example")]
    public void Url_must_be_https_and_is_not_in_the_message(string url)
    {
        var settings = Complete();
        settings["DYNAMICS_NATIVE_ODATA_URI"] = url;

        var result = CheckSettings(settings, "Test");

        Assert.True(result.Failed);
        Assert.DoesNotContain(url, result.FailureMessage);
    }

    private static Dictionary<string, string?> Complete() =>
        new()
        {
            ["DYNAMICS_NATIVE_ODATA_URI"] = "https://org.example",
            ["DYNAMICS_AAD_TENANT_ID"] = "tenant",
            ["DYNAMICS_APP_REG_CLIENT_ID"] = "client",
            ["DYNAMICS_APP_REG_CLIENT_KEY"] = "secret-value",
        };

    private static DataverseOptions Read(Dictionary<string, string?> settings)
    {
        var options = new DataverseOptions();
        options.ReadConnection(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return options;
    }

    private static ValidateOptionsResult CheckSettings(
        Dictionary<string, string?> settings,
        string? tier
    )
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("DEPLOYMENT_TIER", tier)])
            .Build();
        return new DataverseConnectionCheck(configuration).Validate(null, Read(settings));
    }

    private static DataverseConnection Connection(Dictionary<string, string?> settings) =>
        new(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            Options.Create(Read(settings)),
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
