using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Configuration;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Models;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services.Interfaces;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Utilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services;

public sealed class AzureBlobStorageService : IAzureBlobStorageService, IDisposable
{
    private readonly BlobContainerClient _container;
    private readonly ILogger<AzureBlobStorageService> _logger;
    private readonly bool _ensureContainerExists;
    private readonly int _maxSegmentLength;
    private readonly int _maxTotalLength;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private bool _initialized;

    public AzureBlobStorageService(BlobServiceClient client, IOptions<AzureBlobStorageOptions> options,
        ILogger<AzureBlobStorageService> logger)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        var settings = options.Value;
        var validation = new AzureBlobStorageOptionsValidator().Validate(null, settings);
        if (validation.Failed)
        {
            throw new OptionsValidationException(AzureBlobStorageOptions.SectionName, typeof(AzureBlobStorageOptions), validation.Failures);
        }
        _container = client.GetBlobContainerClient(settings.ContainerName);
        _ensureContainerExists = settings.EnsureContainerExists;
        _maxSegmentLength = settings.MaxSegmentLength;
        _maxTotalLength = settings.MaxTotalLength;
        _logger = logger;
    }

    public async Task EnsureContainerExistsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_ensureContainerExists)
        {
            return;
        }
        await _initializationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_initialized)
            {
                await ExecuteAsync(nameof(EnsureContainerExistsAsync), async () =>
                {
                    await _container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken).ConfigureAwait(false);
                    return true;
                }).ConfigureAwait(false);
                _initialized = true;
            }
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    public Task<bool> FolderExistsAsync(string entityName, string folderName, CancellationToken cancellationToken = default)
        => FolderExistsByKeyAsync(FolderKey(entityName, folderName), cancellationToken);

    public Task<BlobFolderItem> CreateFolderAsync(string entityName, string folderName, CancellationToken cancellationToken = default)
        => CreateFolderByKeyAsync(FolderKey(entityName, folderName), cancellationToken);

    public Task<BlobFolderItem> CreateFolderByRelativeUrlAsync(string relativeUrl, CancellationToken cancellationToken = default)
        => CreateFolderByKeyAsync(ParseKey(relativeUrl), cancellationToken);

    public Task<bool> DeleteFolderAsync(string entityName, string folderName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderName);
        var prefix = FolderKey(entityName, folderName) + "/";
        return ExecuteAsync(nameof(DeleteFolderAsync), async () =>
        {
            await EnsureContainerExistsAsync(cancellationToken).ConfigureAwait(false);
            await foreach (var blob in _container.GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix, cancellationToken).ConfigureAwait(false))
            {
                await DeleteBlobAsync(blob.Name, cancellationToken).ConfigureAwait(false);
            }
            return true;
        });
    }

    public async Task<IReadOnlyList<BlobFolderItem>> FindFolderOneAsync(string entityName, string folderGuidSegment,
        CancellationToken cancellationToken = default)
    {
        var matches = await FindFoldersAsync(entityName, searchGuid: folderGuidSegment, cancellationToken: cancellationToken).ConfigureAwait(false);
        return await SelectBestFolderAsync(matches, true, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<BlobFolderItem>> FindFolderTwoAsync(string parentRelativePath, string rawFolderName,
        CancellationToken cancellationToken = default)
    {
        var parent = ParseKey(parentRelativePath);
        var key = parent + "/" + BlobPathSanitizer.FixSegment(rawFolderName, parent.Split('/')[0]);
        ValidateKey(key);
        return await FolderExistsByKeyAsync(key, cancellationToken).ConfigureAwait(false)
            ? new[] { FolderItem(key) } : Array.Empty<BlobFolderItem>();
    }

    public async Task<IReadOnlyList<BlobFolderItem>> FindFolderThreeAsync(string parentRelativePath, string rawFolderNameSegment,
        string rawFolderGuidSegment, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawFolderNameSegment);
        var guid = BlobPathSanitizer.SanitizeGuid(rawFolderGuidSegment);
        var children = await GetChildFoldersAsync(ParseKey(parentRelativePath), cancellationToken).ConfigureAwait(false);
        var matches = children.Where(f => f.Name.Contains(guid, StringComparison.OrdinalIgnoreCase)).ToArray();
        return await SelectBestFolderAsync(matches, false, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<BlobFolderItem>> FindFoldersAsync(string entityName, string? searchString = null,
        string? searchGuid = null, CancellationToken cancellationToken = default)
    {
        var guid = string.IsNullOrEmpty(searchGuid) ? null : BlobPathSanitizer.SanitizeGuid(searchGuid);
        var folders = await GetChildFoldersAsync(FolderKey(entityName, string.Empty), cancellationToken).ConfigureAwait(false);
        return folders.Where(f => (string.IsNullOrEmpty(searchString) || f.Name.Contains(searchString, StringComparison.Ordinal))
            && (guid == null || f.Name.Contains(guid, StringComparison.OrdinalIgnoreCase))).ToArray();
    }

    public async Task<string> EnsureFolderPathAsync(string entityName, IReadOnlyList<BlobFolderSegment> folderPath,
        CancellationToken cancellationToken = default)
    {
        var parent = FolderKey(entityName, string.Empty);
        ArgumentNullException.ThrowIfNull(folderPath);
        if (folderPath.Count is < 1 or > 3)
        {
            throw new ArgumentException("Between one and three folder segments are required.", nameof(folderPath));
        }
        // Validate every segment before making any storage changes.
        foreach (var segment in folderPath)
        {
            ArgumentNullException.ThrowIfNull(segment);
            if (!string.IsNullOrWhiteSpace(segment.FolderName))
            {
                BlobPathSanitizer.FixSegment(segment.FolderName, entityName);
            }
            else
            {
                BlobPathSanitizer.BuildFolderNameFromSegment(segment.FolderNameSegment!, segment.FolderGuidSegment!,
                    _maxSegmentLength, entityName);
            }
        }
        for (var index = 0; index < folderPath.Count; index++)
        {
            var segment = folderPath[index];
            var maxLength = _maxSegmentLength;
            if (index == 2)
            {
                maxLength = Math.Min(maxLength,
                    Math.Min(_maxTotalLength, BlobPathSanitizer.NestedPathLimit) - BlobPathSanitizer.ReservedFileNameLength - parent.Length - 3);
            }
            if (maxLength < 1)
            {
                throw new ArgumentException("The parent path leaves no room for the nested folder and filename.", nameof(folderPath));
            }
            string name;
            IReadOnlyList<BlobFolderItem> matches;
            if (!string.IsNullOrWhiteSpace(segment.FolderName))
            {
                name = BlobPathSanitizer.Truncate(BlobPathSanitizer.FixSegment(segment.FolderName, entityName), maxLength);
                matches = await FindFolderTwoAsync("/" + parent, name, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                name = BlobPathSanitizer.BuildFolderNameFromSegment(segment.FolderNameSegment!, segment.FolderGuidSegment!, maxLength, entityName);
                matches = index == 0
                    ? await FindFolderOneAsync(entityName, segment.FolderGuidSegment!, cancellationToken).ConfigureAwait(false)
                    : await FindFolderThreeAsync("/" + parent, segment.FolderNameSegment!, segment.FolderGuidSegment!, cancellationToken).ConfigureAwait(false);
            }
            parent = matches.Count > 0 ? ParseKey(matches[0].ServerRelativeUrl) : parent + "/" + name;
            ValidateKey(parent);
            if (index == 2 && parent.Length + 2 + BlobPathSanitizer.ReservedFileNameLength > Math.Min(_maxTotalLength, BlobPathSanitizer.NestedPathLimit))
            {
                throw new ArgumentException("The existing nested folder exceeds the compatible path budget.", nameof(folderPath));
            }
            if (matches.Count == 0)
            {
                await CreateFolderByKeyAsync(parent, cancellationToken).ConfigureAwait(false);
            }
        }
        return "/" + parent;
    }

    public Task<string> UploadFileAsync(string entityName, string folderName, string fileName, byte[] data,
        string contentType, CancellationToken cancellationToken = default)
        => UploadFileAsync<IReadOnlyDictionary<string, string>>(entityName, folderName, fileName, data, contentType, null, cancellationToken);

    public Task<string> UploadFileAsync(string entityName, string folderName, string fileName, Stream data,
        string contentType, CancellationToken cancellationToken = default)
        => UploadFileAsync<IReadOnlyDictionary<string, string>>(entityName, folderName, fileName, data, contentType, null, cancellationToken);

    public async Task<string> UploadFileAsync<TMetadata>(string entityName, string folderName, string fileName, byte[] data,
        string contentType, TMetadata? metadata, CancellationToken cancellationToken = default)
        where TMetadata : class, IReadOnlyDictionary<string, string>
    {
        ArgumentNullException.ThrowIfNull(data);
        using var stream = new MemoryStream(data, writable: false);

        return await UploadFileAsync(entityName, folderName, fileName, stream, contentType, metadata, cancellationToken).ConfigureAwait(false);
    }

    public Task<string> UploadFileAsync<TMetadata>(string entityName, string folderName, string fileName, Stream data,
        string contentType, TMetadata? metadata, CancellationToken cancellationToken = default)
        where TMetadata : class, IReadOnlyDictionary<string, string>
    {
        var parent = FolderKey(entityName, folderName);
        var name = GetTruncatedFileName(fileName, entityName, folderName);
        var suppliedMetadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (metadata != null)
        {
            foreach (var entry in metadata)
            {
                suppliedMetadata.Add(entry.Key, entry.Value);
            }
        }
        return UploadToFolderAsync(parent, name, data, contentType, cancellationToken, suppliedMetadata);
    }

    public async Task<string> EnsureBlobFolderPathAsync(string entityName, IReadOnlyList<BlobFolderSegment> folderPath,
       CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderPath);
        if (folderPath.Count is < 1 or > 3)
        {
            throw new ArgumentException("Between one and three folder segments are required.", nameof(folderPath));
        }
        cancellationToken.ThrowIfCancellationRequested();
        var segments = new List<string> { FolderKey(entityName, string.Empty) };
        foreach (var segment in folderPath)
        {
            ArgumentNullException.ThrowIfNull(segment);
            segments.Add(!string.IsNullOrWhiteSpace(segment.FolderName)
                ? BlobPathSanitizer.Truncate(BlobPathSanitizer.FixSegment(segment.FolderName, entityName), _maxSegmentLength)
                : BlobPathSanitizer.BuildFolderNameFromSegment(segment.FolderNameSegment!, segment.FolderGuidSegment!,
                    _maxSegmentLength, entityName));
        }
        var key = string.Join("/", segments);
        ValidateKey(key);
        // A single leaf marker makes the entire virtual folder hierarchy exist.
        var folder = await CreateFolderByKeyAsync(key, cancellationToken).ConfigureAwait(false);
        return folder.ServerRelativeUrl;
    }


    public async Task<(string FileName, string ServerRelativeUrl)> UploadFileWithFolderPathAsync(string entityName,
        IReadOnlyList<BlobFolderSegment> folderPath, string fileName, byte[] data, string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        BlobPathSanitizer.FixFileName(fileName, _maxSegmentLength);
        var relativeUrl = await EnsureFolderPathAsync(entityName, folderPath, cancellationToken).ConfigureAwait(false);
        var parent = ParseKey(relativeUrl);
        var totalLength = folderPath.Count == 3 ? Math.Min(_maxTotalLength, BlobPathSanitizer.NestedPathLimit) : _maxTotalLength;
        var name = BlobPathSanitizer.FixFileName(fileName, Math.Min(_maxSegmentLength, totalLength - parent.Length - 2));
        using var stream = new MemoryStream(data, writable: false);
        await UploadToFolderAsync(parent, name, stream, contentType, cancellationToken).ConfigureAwait(false);
        // The existing UploadFileWithFolderPath contract returns the folder URL, not the file URL.
        return (name, relativeUrl);
    }

    public Task<byte[]> DownloadFileAsync(string serverRelativeUrl, CancellationToken cancellationToken = default)
    {
        var key = ParseFileKey(serverRelativeUrl);
        return ExecuteAsync(nameof(DownloadFileAsync), async () =>
        {
            await EnsureContainerExistsAsync(cancellationToken).ConfigureAwait(false);
            var result = await _container.GetBlobClient(key).DownloadContentAsync(cancellationToken).ConfigureAwait(false);
            return result.Value.Content.ToArray();
        });
    }

    public Task<bool> DeleteFileAsync(string serverRelativeUrl, CancellationToken cancellationToken = default)
    {
        var key = ParseFileKey(serverRelativeUrl);
        return ExecuteAsync(nameof(DeleteFileAsync), async () =>
        {
            await EnsureContainerExistsAsync(cancellationToken).ConfigureAwait(false);
            await DeleteBlobAsync(key, cancellationToken).ConfigureAwait(false);
            return true;
        });
    }

    public Task<bool> DeleteFileAsync(string entityName, string folderName, string fileName, CancellationToken cancellationToken = default)
        => DeleteFileAsync(GetServerRelativeUrl(entityName, folderName) + "/" + GetTruncatedFileName(fileName, entityName, folderName), cancellationToken);

    public Task<bool> FileExistsAsync(string serverRelativeUrl, CancellationToken cancellationToken = default)
    {
        var key = ParseFileKey(serverRelativeUrl);
        return ExecuteAsync(nameof(FileExistsAsync), async () =>
        {
            await EnsureContainerExistsAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await _container.GetBlobClient(key).GetPropertiesAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (RequestFailedException ex) when (IsMissingBlob(ex))
            {
                return false;
            }
        });
    }

    public async Task<bool> FileExistsInFolderAsync(string entityName, string folderName, string? documentType,
        string serverRelativeUrl, CancellationToken cancellationToken = default)
    {
        var key = ParseFileKey(serverRelativeUrl);
        var parent = FolderKey(entityName, folderName);
        if (!string.Equals(key[..key.LastIndexOf('/')], parent, StringComparison.Ordinal))
        {
            return false;
        }
        var type = DocumentType(key[(key.LastIndexOf('/') + 1)..]);
        return (string.IsNullOrEmpty(documentType) || type == documentType)
            && await FileExistsAsync(serverRelativeUrl, cancellationToken).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<BlobFileDetails>> GetFileDetailsListInFolderAsync(string entityName, string folderName,
        string? documentType = null, CancellationToken cancellationToken = default)
        => GetFilesByKeyAsync(FolderKey(entityName, folderName), documentType, cancellationToken);

    public string GetServerRelativeUrl(string entityName, string folderName) => "/" + FolderKey(entityName, folderName);

    public string GetTruncatedFileName(string fileName, string entityName, string folderName)
        => BlobPathSanitizer.GetTruncatedFileName(fileName, entityName, folderName, _maxSegmentLength, _maxTotalLength);

    private Task<string> UploadToFolderAsync(string parent, string name, Stream data, string contentType,
        CancellationToken cancellationToken, IReadOnlyDictionary<string, string>? metadata = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        if (!data.CanRead)
        {
            throw new ArgumentException("The upload stream must be readable.", nameof(data));
        }

        return ExecuteAsync(nameof(UploadFileAsync), async () =>
        {
            await CreateFolderByKeyAsync(parent, cancellationToken).ConfigureAwait(false);

            var blob = _container.GetBlobClient(parent + "/" + name);
            var options = new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } };
            if (metadata != null)
            {
                var mergedMetadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    var properties = (await blob.GetPropertiesAsync(cancellationToken: cancellationToken).ConfigureAwait(false)).Value;
                    foreach (var entry in properties.Metadata)
                    {
                        mergedMetadata.Add(entry.Key, entry.Value);
                    }
                    options.Conditions = new BlobRequestConditions { IfMatch = properties.ETag };
                }
                catch (RequestFailedException ex) when (IsMissingBlob(ex))
                {
                    options.Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All };
                }
                foreach (var entry in metadata)
                {
                    mergedMetadata[entry.Key] = entry.Value;
                }
                options.Metadata = mergedMetadata;
            }
            await blob.UploadAsync(data, options, cancellationToken).ConfigureAwait(false);
            return name;
        });
    }

    private Task<BlobFolderItem> CreateFolderByKeyAsync(string key, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        return ExecuteAsync(nameof(CreateFolderAsync), async () =>
        {
            await EnsureContainerExistsAsync(cancellationToken).ConfigureAwait(false);
            var marker = _container.GetBlobClient(key + "/" + BlobPathSanitizer.FolderMarker);
            try
            {
                using var empty = new MemoryStream(Array.Empty<byte>(), writable: false);
                await marker.UploadAsync(empty, new BlobUploadOptions
                {
                    Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
                    HttpHeaders = new BlobHttpHeaders { ContentType = "application/octet-stream" }
                }, cancellationToken).ConfigureAwait(false);
            }
            catch (RequestFailedException ex) when ((ex.Status == 409 && ex.ErrorCode == "BlobAlreadyExists")
                || (ex.Status == 412 && ex.ErrorCode == "ConditionNotMet"))
            {
                // Conditional creation must not overwrite an existing marker or reset its creation time.
            }
            var properties = (await marker.GetPropertiesAsync(cancellationToken: cancellationToken).ConfigureAwait(false)).Value;
            return FolderItem(key, properties.CreatedOn, properties.LastModified);
        });
    }

    private Task<bool> FolderExistsByKeyAsync(string key, CancellationToken cancellationToken)
        => ExecuteAsync(nameof(FolderExistsAsync), async () =>
        {
            await EnsureContainerExistsAsync(cancellationToken).ConfigureAwait(false);
            await foreach (var page in _container.GetBlobsAsync(BlobTraits.None, BlobStates.None, key + "/", cancellationToken)
                .AsPages(pageSizeHint: 1).ConfigureAwait(false))
            {
                if (page.Values.Count > 0)
                {
                    return true;
                }
            }
            return false;
        });

    private Task<IReadOnlyList<BlobFileDetails>> GetFilesByKeyAsync(string key, string? documentType, CancellationToken cancellationToken)
        => ExecuteAsync<IReadOnlyList<BlobFileDetails>>(nameof(GetFileDetailsListInFolderAsync), async () =>
        {
            await EnsureContainerExistsAsync(cancellationToken).ConfigureAwait(false);

            var files = new List<BlobFileDetails>();
            await foreach (var item in _container.GetBlobsByHierarchyAsync(BlobTraits.None, BlobStates.None, "/", key + "/",
                cancellationToken).ConfigureAwait(false))
            {
                if (!item.IsBlob)
                {
                    continue;
                }

                var blob = item.Blob;
                var name = blob.Name[(key.Length + 1)..];
                if (name.Equals(BlobPathSanitizer.FolderMarker, StringComparison.OrdinalIgnoreCase) || name.Contains('/'))
                {
                    continue;
                }

                var type = DocumentType(name);
                if (!string.IsNullOrEmpty(documentType) && type != documentType)
                {
                    continue;
                }

                files.Add(new BlobFileDetails
                {
                    Name = name,
                    DocumentType = type,
                    Size = blob.Properties.ContentLength ?? throw new InvalidOperationException("Storage did not return the file size."),
                    ContentType = blob.Properties.ContentType,
                    TimeCreated = blob.Properties.CreatedOn,
                    TimeLastModified = blob.Properties.LastModified,
                    ServerRelativeUrl = "/" + blob.Name
                });
            }

            return files;
        });

    private Task<IReadOnlyList<BlobFolderItem>> GetChildFoldersAsync(string key, CancellationToken cancellationToken)
        => ExecuteAsync<IReadOnlyList<BlobFolderItem>>(nameof(FindFoldersAsync), async () =>
        {
            await EnsureContainerExistsAsync(cancellationToken).ConfigureAwait(false);
            var folders = new List<BlobFolderItem>();
            await foreach (var item in _container.GetBlobsByHierarchyAsync(BlobTraits.None, BlobStates.None, "/", key + "/",
                cancellationToken).ConfigureAwait(false))
            {
                if (item.IsPrefix)
                {
                    folders.Add(FolderItem(item.Prefix.TrimEnd('/')));
                }
            }
            return folders;
        });

    private async Task<IReadOnlyList<BlobFolderItem>> SelectBestFolderAsync(IReadOnlyList<BlobFolderItem> folders,
        bool countSubfolders, CancellationToken cancellationToken)
    {
        if (folders.Count <= 1)
        {
            return folders;
        }
        var candidates = new List<(BlobFolderItem Folder, int Files, int Folders)>();
        foreach (var folder in folders)
        {
            var key = ParseKey(folder.ServerRelativeUrl);
            var files = await GetFilesByKeyAsync(key, null, cancellationToken).ConfigureAwait(false);
            var children = countSubfolders ? (await GetChildFoldersAsync(key, cancellationToken).ConfigureAwait(false)).Count : 0;
            candidates.Add((folder, files.Count, children));
        }
        return new[] { candidates.OrderByDescending(c => c.Files).ThenByDescending(c => c.Folders)
            .ThenBy(c => c.Folder.ServerRelativeUrl, StringComparer.Ordinal).First().Folder };
    }

    private async Task DeleteBlobAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await _container.GetBlobClient(key).DeleteAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (RequestFailedException ex) when (IsMissingBlob(ex))
        {
            // Deletion is idempotent for a missing blob, not for a missing container or access failure.
        }
    }

    private async Task<T> ExecuteAsync<T>(string operation, Func<Task<T>> action)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (RequestFailedException ex)
        {
            _logger.LogError("Blob operation {Operation} failed with status {Status} and code {ErrorCode}.", operation, ex.Status, ex.ErrorCode);
            throw new AzureBlobStorageException(operation, ex);
        }
    }

    private static bool IsMissingBlob(RequestFailedException ex) => ex.Status == 404 && ex.ErrorCode == "BlobNotFound";
    private static string DocumentType(string name) => name.IndexOf("__", StringComparison.Ordinal) is var index && index >= 0 ? name[..index] : string.Empty;
    private string FolderKey(string entityName, string folderName) => BlobPathSanitizer.GetFolderKey(entityName, folderName, _maxSegmentLength, _maxTotalLength);
    private void ValidateKey(string key) => BlobPathSanitizer.ValidateKeyLength(key, _maxSegmentLength, _maxTotalLength);

    private string ParseKey(string relativeUrl)
    {
        var key = BlobPathSanitizer.ParseBlobKeyFromServerRelativeUrl(relativeUrl);
        ValidateKey(key);
        return key;
    }

    private string ParseFileKey(string relativeUrl)
    {
        var key = ParseKey(relativeUrl);
        if (!key.Contains('/'))
        {
            throw new ArgumentException("A file path must include an entity and filename.", nameof(relativeUrl));
        }
        return key;
    }

    private static BlobFolderItem FolderItem(string key, DateTimeOffset? created = null, DateTimeOffset? modified = null)
        => new()
        {
            Name = key[(key.LastIndexOf('/') + 1)..],
            ServerRelativeUrl = "/" + key,
            TimeCreated = created,
            TimeLastModified = modified
        };

    public void Dispose() => _initializationLock.Dispose();
}