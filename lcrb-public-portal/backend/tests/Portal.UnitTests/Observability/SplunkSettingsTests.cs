using Microsoft.Extensions.Configuration;
using Portal.Host.Observability;

namespace Portal.UnitTests.Observability;

public class SplunkSettingsTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", " ")]
    public void Sink_is_off_without_url_and_token(string? url, string? token) =>
        Assert.Null(SplunkSettings.From(Config(url, token, null)));

    [Theory]
    [InlineData("https://splunk.example:8088", null)]
    [InlineData(null, "token-value")]
    [InlineData("https://splunk.example:8088", " ")]
    public void Url_or_token_alone_is_an_error_without_the_value(string? url, string? token)
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            SplunkSettings.From(Config(url, token, null))
        );

        Assert.Contains("SPLUNK_COLLECTOR_URL", error.Message);
        Assert.Contains("SPLUNK_TOKEN", error.Message);
        Assert.DoesNotContain("splunk.example", error.Message);
        Assert.DoesNotContain("token-value", error.Message);
    }

    [Fact]
    public void Sink_is_on_with_url_and_token()
    {
        var settings = SplunkSettings.From(Config("https://splunk.example:8088", "token", null));

        Assert.NotNull(settings);
        Assert.Equal("https://splunk.example:8088", settings.CollectorUrl);
        Assert.Equal("token", settings.Token);
        Assert.Null(settings.Channel);
    }

    [Fact]
    public void Channel_is_read_when_set() =>
        Assert.Equal(
            "channel-1",
            SplunkSettings
                .From(Config("https://splunk.example:8088", "token", "channel-1"))!
                .Channel
        );

    private static IConfiguration Config(string? url, string? token, string? channel) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["SPLUNK_COLLECTOR_URL"] = url,
                    ["SPLUNK_TOKEN"] = token,
                    ["SPLUNK_CHANNEL"] = channel,
                }
            )
            .Build();
}
