using Microsoft.Extensions.Configuration;
using Portal.Host.Observability;

namespace Portal.UnitTests.Observability;

public class SplunkSettingsTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("https://splunk.example:8088", null)]
    [InlineData(null, "token")]
    [InlineData("https://splunk.example:8088", " ")]
    public void Sink_is_off_unless_url_and_token_exist(string? url, string? token) =>
        Assert.Null(SplunkSettings.From(Config(url, token, null)));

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
