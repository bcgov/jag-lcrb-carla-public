using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace Portal.Integrations.Dataverse;

internal sealed class DataverseOptions
{
    public const string Section = "Dataverse";

    [Range(1, 1440)]
    public int CacheMinutes { get; init; } = 60;

    [Range(0, 10)]
    public int MaxRetries { get; init; } = 3;

    [Range(1, 30)]
    public int RetryDelaySeconds { get; init; } = 2;

    public string? Url { get; set; }

    public string? TenantId { get; set; }

    public string? ClientId { get; set; }

    public string? ClientKey { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Url)
        && !string.IsNullOrWhiteSpace(TenantId)
        && !string.IsNullOrWhiteSpace(ClientId)
        && !string.IsNullOrWhiteSpace(ClientKey);

    // The shared library reads the same variable names.
    public void ReadConnection(IConfiguration configuration)
    {
        Url = configuration["DYNAMICS_NATIVE_ODATA_URI"];
        if (string.IsNullOrWhiteSpace(Url))
        {
            Url = configuration["DYNAMICS_ODATA_URI"];
        }

        TenantId = configuration["DYNAMICS_AAD_TENANT_ID"];
        ClientId = configuration["DYNAMICS_APP_REG_CLIENT_ID"];
        ClientKey = configuration["DYNAMICS_APP_REG_CLIENT_KEY"];
    }
}
