using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Models;

namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services.Interfaces;

public interface IAzureBlobStorageService
{
    Task EnsureContainerExistsAsync(CancellationToken cancellationToken = default);
    Task<bool> FolderExistsAsync(string entityName, string folderName, CancellationToken cancellationToken = default);
    Task<BlobFolderItem> CreateFolderAsync(string entityName, string folderName, CancellationToken cancellationToken = default);
    Task<BlobFolderItem> CreateFolderByRelativeUrlAsync(string relativeUrl, CancellationToken cancellationToken = default);
    Task<bool> DeleteFolderAsync(string entityName, string folderName, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlobFolderItem>> FindFolderOneAsync(string entityName, string folderGuidSegment, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlobFolderItem>> FindFolderTwoAsync(string parentRelativePath, string rawFolderName, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlobFolderItem>> FindFolderThreeAsync(string parentRelativePath, string rawFolderNameSegment, string rawFolderGuidSegment, CancellationToken cancellationToken = default);
    Task<string> EnsureFolderPathAsync(string entityName, IReadOnlyList<BlobFolderSegment> folderPath, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlobFolderItem>> FindFoldersAsync(string entityName, string? searchString = null, string? searchGuid = null, CancellationToken cancellationToken = default);
    Task<string> UploadFileAsync(string entityName, string folderName, string fileName, byte[] data, string contentType, CancellationToken cancellationToken = default);
    Task<string> UploadFileAsync(string entityName, string folderName, string fileName, Stream data, string contentType, CancellationToken cancellationToken = default);
    Task<string> UploadFileAsync<TMetadata>(string entityName, string folderName, string fileName, byte[] data, string contentType, TMetadata? metadata, CancellationToken cancellationToken = default) where TMetadata : class, IReadOnlyDictionary<string, string>;
    Task<string> UploadFileAsync<TMetadata>(string entityName, string folderName, string fileName, Stream data, string contentType, TMetadata? metadata, CancellationToken cancellationToken = default) where TMetadata : class, IReadOnlyDictionary<string, string>;
    Task<(string FileName, string ServerRelativeUrl)> UploadFileWithFolderPathAsync(string entityName, IReadOnlyList<BlobFolderSegment> folderPath, string fileName, byte[] data, string contentType, CancellationToken cancellationToken = default);
    Task<(string FileName, string ServerRelativeUrl)> UploadFileWithFolderPathAsync<TMetadata>(string entityName, IReadOnlyList<BlobFolderSegment> folderPath, string fileName, byte[] data, string contentType, TMetadata? metadata, CancellationToken cancellationToken = default) where TMetadata : class, IReadOnlyDictionary<string, string>;
    Task<byte[]> DownloadFileAsync(string serverRelativeUrl, CancellationToken cancellationToken = default);
    Task<bool> DeleteFileAsync(string serverRelativeUrl, CancellationToken cancellationToken = default);
    Task<bool> DeleteFileAsync(string entityName, string folderName, string fileName, CancellationToken cancellationToken = default);
    Task<bool> FileExistsAsync(string serverRelativeUrl, CancellationToken cancellationToken = default);
    Task<bool> FileExistsInFolderAsync(string entityName, string folderName, string? documentType, string serverRelativeUrl, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlobFileDetails>> GetFileDetailsListInFolderAsync(string entityName, string folderName, string? documentType = null, CancellationToken cancellationToken = default);
    string GetServerRelativeUrl(string entityName, string folderName);
    string GetTruncatedFileName(string fileName, string entityName, string folderName);
}
