namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Models;

public sealed class BlobFileDetails
{
    public string Name { get; init; } = string.Empty;
    public string DocumentType { get; init; } = string.Empty;
    public long Size { get; init; }
    public string ServerRelativeUrl { get; init; } = string.Empty;
    public DateTimeOffset? TimeCreated { get; init; }
    public DateTimeOffset? TimeLastModified { get; init; }
    public string? ContentType { get; init; }
}

public sealed class BlobFolderItem
{
    public string Name { get; init; } = string.Empty;
    public string ServerRelativeUrl { get; init; } = string.Empty;
    // Implicit virtual folders do not have storage timestamps.
    public DateTimeOffset? TimeCreated { get; init; }
    public DateTimeOffset? TimeLastModified { get; init; }
}

public sealed class BlobFolderSegment
{
    public string? FolderNameSegment { get; init; }
    public string? FolderGuidSegment { get; init; }
    public string? FolderName { get; init; }
}
