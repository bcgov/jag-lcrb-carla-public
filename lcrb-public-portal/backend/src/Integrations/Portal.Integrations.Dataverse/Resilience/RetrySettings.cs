using Microsoft.PowerPlatform.Dataverse.Client;

namespace Portal.Integrations.Dataverse.Resilience;

// The client retries throttled calls itself and waits for Retry-After; only its limits are set here.
internal static class RetrySettings
{
    public static void Apply(ServiceClient client, DataverseOptions options)
    {
        client.MaxRetryCount = options.MaxRetries;
        client.RetryPauseTime = TimeSpan.FromSeconds(options.RetryDelaySeconds);
    }
}
