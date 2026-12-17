namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Configuration;

public sealed class AzureBlobStorageOptions
{
    public const string SectionName = "AzureBlobStorage";

    public string? ContainerName { get; set; } // will not start unless set, validated by AzureBlobStorageOptionsValidator
    public string? ServiceUri { get; set; }
    public string? ConnectionString { get; set; }
    public bool EnsureContainerExists { get; set; }
    public int MaxRetries { get; set; } = 3;
    public int MaxSegmentLength { get; set; } = 128;
    public int MaxTotalLength { get; set; } = 260;
}
