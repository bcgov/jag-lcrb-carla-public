namespace Portal.Host.Observability;

internal sealed record SplunkSettings(string CollectorUrl, string Token, string? Channel)
{
    // Returns null when both the URL and the token are missing, so the Splunk sink stays off.
    public static SplunkSettings? From(IConfiguration configuration)
    {
        var url = configuration["SPLUNK_COLLECTOR_URL"];
        var token = configuration["SPLUNK_TOKEN"];
        if (string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException(
                "SPLUNK_COLLECTOR_URL and SPLUNK_TOKEN must both be set, or both be empty"
            );
        }

        var channel = configuration["SPLUNK_CHANNEL"];
        return new SplunkSettings(url, token, string.IsNullOrWhiteSpace(channel) ? null : channel);
    }
}
