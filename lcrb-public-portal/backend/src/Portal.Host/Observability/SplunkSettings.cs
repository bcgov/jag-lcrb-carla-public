namespace Portal.Host.Observability;

internal sealed record SplunkSettings(string CollectorUrl, string Token, string? Channel)
{
    // Returns null when the URL or the token is missing, so the Splunk sink stays off.
    public static SplunkSettings? From(IConfiguration configuration)
    {
        var url = configuration["SPLUNK_COLLECTOR_URL"];
        var token = configuration["SPLUNK_TOKEN"];
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var channel = configuration["SPLUNK_CHANNEL"];
        return new SplunkSettings(url, token, string.IsNullOrWhiteSpace(channel) ? null : channel);
    }
}
