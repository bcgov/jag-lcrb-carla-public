using System.ComponentModel.DataAnnotations;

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
}
