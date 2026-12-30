using System.Text;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Configuration;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Models;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace AzureBlobStorage.Tests;

public partial class AzureBlobStorageServiceTests
{
    private const string GuidText = "12345678-90ab-cdef-1234-567890abcdef";
    private const string GuidSuffix = "1234567890ABCDEF1234567890ABCDEF";

    [Fact]
    public async Task OperationsUseExistingContainerWithoutCreatingIt()
    {
        using var fixture = new StorageFixture();
        var data = new byte[] { 1, 2 };

        await fixture.Service.CreateFolderAsync("account", "Folder");
        var name = await fixture.Service.UploadFileAsync("account", "Folder", "file.txt", data, "text/plain");
        Assert.True(await fixture.Service.FileExistsAsync("/account/Folder/" + name));
        Assert.Equal(data, await fixture.Service.DownloadFileAsync("/account/Folder/" + name));
        Assert.Single(await fixture.Service.GetFileDetailsListInFolderAsync("account", "Folder"));
        Assert.Single(await fixture.Service.FindFoldersAsync("account"));
        Assert.True(await fixture.Service.DeleteFileAsync("/account/Folder/" + name));
        Assert.True(await fixture.Service.DeleteFolderAsync("account", "Folder"));
        Assert.Empty(fixture.Data);

        fixture.Container.Verify(c => c.CreateIfNotExistsAsync(It.IsAny<PublicAccessType>(), It.IsAny<IDictionary<string, string>>(),
            It.IsAny<BlobContainerEncryptionScopeOptions>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task MissingContainerIsReportedByFolderAndUploadOperations()
    {
        using var fixture = new StorageFixture();
        fixture.Container.Setup(c => c.GetBlobsAsync(It.IsAny<BlobTraits>(), It.IsAny<BlobStates>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Throws(StorageError(404, "ContainerNotFound"));
        fixture.Container.Setup(c => c.GetBlobsByHierarchyAsync(It.IsAny<BlobTraits>(), It.IsAny<BlobStates>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Throws(StorageError(404, "ContainerNotFound"));
        fixture.Blob("account/Folder/.folder")
            .Setup(b => b.UploadAsync(It.IsAny<Stream>(), It.IsAny<BlobUploadOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(StorageError(404, "ContainerNotFound"));

        var folderExists = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.FolderExistsAsync("account", "Folder"));
        var listing = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.GetFileDetailsListInFolderAsync("account", "Folder"));
        var deletion = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.DeleteFolderAsync("account", "Folder"));
        var upload = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.UploadFileAsync("account", "Folder", "file.txt", new byte[] { 1 }, "text/plain"));

        foreach (var error in new[] { folderExists, listing, deletion, upload })
        {
            Assert.Equal(404, error.Status);
            Assert.Equal("ContainerNotFound", error.ErrorCode);
        }
        Assert.Empty(fixture.Data);
    }

    [Fact]
    public async Task EmptyFoldersAreDiscoverableAndCreationIsIdempotent()
    {
        using var fixture = new StorageFixture();
        Assert.False(await fixture.Service.FolderExistsAsync("application", "Empty"));
        var first = await fixture.Service.CreateFolderAsync("application", "Empty");
        var second = await fixture.Service.CreateFolderAsync("application", "Empty");
        Assert.Equal("/adoxio_application/Empty", first.ServerRelativeUrl);
        Assert.Equal(StorageFixture.Created, first.TimeCreated);
        Assert.Equal(first.TimeCreated, second.TimeCreated);
        Assert.True(await fixture.Service.FolderExistsAsync("application", "Empty"));
        Assert.Empty(await fixture.Service.GetFileDetailsListInFolderAsync("application", "Empty"));
        Assert.Equal("Empty", Assert.Single(await fixture.Service.FindFoldersAsync("application")).Name);
        Assert.Single(fixture.Data);
        Assert.Empty(fixture.Data["adoxio_application/Empty/.folder"].Bytes);
    }

    [Fact]
    public async Task UploadDownloadOverwriteAndDeleteRoundTripPreservesBytesAndContentType()
    {
        using var fixture = new StorageFixture();
        var payload = Encoding.UTF8.GetBytes("document contents");
        var name = await fixture.Service.UploadFileAsync("application", "Parent/My Folder", "NOTICE__O'Brien.pdf", payload, "application/pdf");
        const string key = "adoxio_application/Parent/My Folder/NOTICE__O'Brien.pdf";
        Assert.Equal("NOTICE__O'Brien.pdf", name);
        Assert.Equal(payload, fixture.Data[key].Bytes);
        Assert.Equal("application/pdf", fixture.Data[key].ContentType);
        Assert.Equal(payload, await fixture.Service.DownloadFileAsync("/adoxio_application/Parent/My%20Folder/NOTICE__O%27Brien.pdf"));
        Assert.True(await fixture.Service.FolderExistsAsync("application", "Parent"));
        Assert.True(await fixture.Service.FileExistsAsync("/" + key));
        await fixture.Service.UploadFileAsync("application", "Parent/My Folder", name, new byte[] { 9, 8 }, "text/plain");
        Assert.Equal(new byte[] { 9, 8 }, await fixture.Service.DownloadFileAsync("/" + key));
        Assert.Equal("text/plain", fixture.Data[key].ContentType);
        Assert.True(await fixture.Service.DeleteFileAsync("/" + key));
        Assert.True(await fixture.Service.DeleteFileAsync("/" + key));
        Assert.False(await fixture.Service.FileExistsAsync("/" + key));
        Assert.True(await fixture.Service.FolderExistsAsync("application", "Parent/My Folder"));
    }

    [Fact]
    public async Task StreamUploadsLeaveCallerStreamOpenAndSupportZeroBytes()
    {
        using var fixture = new StorageFixture();
        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        await fixture.Service.UploadFileAsync("account", "", "root.bin", stream, "application/octet-stream");
        Assert.True(stream.CanRead);
        Assert.Equal(new byte[] { 1, 2, 3 }, fixture.Data["account/root.bin"].Bytes);
        await fixture.Service.UploadFileAsync("account", "", "empty.bin", Array.Empty<byte>(), "application/octet-stream");
        Assert.Empty(await fixture.Service.DownloadFileAsync("/account/empty.bin"));
        Assert.True(await fixture.Service.DeleteFileAsync("account", "", "empty.bin"));
        Assert.False(fixture.Data.ContainsKey("account/empty.bin"));
    }

    [Fact]
    public async Task UploadUsesTheSameTruncationAsPreview()
    {
        using var fixture = new StorageFixture();
        var original = "NOTICE__" + new string('x', 160) + ".pdf";
        var expected = fixture.Service.GetTruncatedFileName(original, "account", "Folder");
        var actual = await fixture.Service.UploadFileAsync("account", "Folder", original, new byte[] { 4 }, "application/pdf");
        Assert.Equal(128, actual.Length);
        Assert.Equal(expected, actual);
        Assert.True(fixture.Data.ContainsKey("account/Folder/" + actual));
    }

    [Fact]
    public async Task FileListingsReadAllPagesAndExcludeMarkersAndNestedFiles()
    {
        using var fixture = new StorageFixture();
        fixture.Put("account/Folder/.folder");
        fixture.Put("account/Folder/NOTICE__one.pdf", new byte[] { 1, 2 });
        fixture.Put("account/Folder/NOTICE__two.pdf", new byte[] { 3 });
        fixture.Put("account/Folder/OTHER__three.pdf");
        fixture.Put("account/Folder/untyped.txt");
        fixture.Put("account/Folder/Child/NOTICE__hidden.pdf");
        fixture.Put("account/FolderOther/NOTICE__outside.pdf");
        var all = await fixture.Service.GetFileDetailsListInFolderAsync("account", "Folder", "");
        Assert.Equal(4, all.Count);
        var filtered = await fixture.Service.GetFileDetailsListInFolderAsync("account", "Folder", "NOTICE");
        Assert.Equal(new[] { "NOTICE__one.pdf", "NOTICE__two.pdf" }, filtered.Select(f => f.Name));
        Assert.All(filtered, f => Assert.Equal("NOTICE", f.DocumentType));
        Assert.Equal(2L, filtered[0].Size);
        Assert.Equal(StorageFixture.Created, filtered[0].TimeCreated);
        Assert.Equal("/account/Folder/NOTICE__one.pdf", filtered[0].ServerRelativeUrl);
        Assert.Empty(await fixture.Service.GetFileDetailsListInFolderAsync("account", "Missing"));
    }

    [Fact]
    public async Task FileExistenceChecksExactFolderTypeAndCase()
    {
        using var fixture = new StorageFixture();
        fixture.Put("account/My Folder/NOTICE__one.pdf");
        Assert.True(await fixture.Service.FileExistsInFolderAsync("account", "My Folder", "NOTICE", "/account/My%20Folder/NOTICE__one.pdf"));
        Assert.True(await fixture.Service.FileExistsInFolderAsync("account", "My Folder", "", "/account/My Folder/NOTICE__one.pdf"));
        Assert.False(await fixture.Service.FileExistsInFolderAsync("account", "My Folder", "OTHER", "/account/My Folder/NOTICE__one.pdf"));
        Assert.False(await fixture.Service.FileExistsInFolderAsync("account", "My", "NOTICE", "/account/My Folder/NOTICE__one.pdf"));
        Assert.False(await fixture.Service.FileExistsAsync("/account/my folder/NOTICE__one.pdf"));
    }

    [Theory]
    [InlineData(403, "AuthorizationPermissionMismatch")]
    [InlineData(404, "ContainerNotFound")]
    [InlineData(429, "TooManyRequests")]
    [InlineData(500, "InternalError")]
    public async Task ExistenceAndDeletionNeverHideServiceFailures(int status, string code)
    {
        using var fixture = new StorageFixture();
        var client = fixture.Blob("account/Folder/file.pdf");
        client.Setup(b => b.GetPropertiesAsync(It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(StorageError(status, code));
        client.Setup(b => b.DeleteAsync(It.IsAny<DeleteSnapshotsOption>(), It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(StorageError(status, code));
        var exists = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.FileExistsAsync("/account/Folder/file.pdf"));
        Assert.Equal(code, exists.ErrorCode);
        Assert.Equal(status, exists.Status);
        Assert.IsType<RequestFailedException>(exists.InnerException);
        var delete = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.DeleteFileAsync("/account/Folder/file.pdf"));
        Assert.Equal(code, delete.ErrorCode);
    }

    [Fact]
    public async Task MissingDownloadIsAnExplicitFailure()
    {
        using var fixture = new StorageFixture();
        var error = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.DownloadFileAsync("/account/missing.pdf"));
        Assert.Equal(404, error.Status);
        Assert.Equal("BlobNotFound", error.ErrorCode);
    }

    [Fact]
    public async Task MarkerCreationDoesNotSwallowUnrelatedConflicts()
    {
        using var fixture = new StorageFixture();
        fixture.Blob("account/Folder/.folder").Setup(b => b.UploadAsync(It.IsAny<Stream>(), It.IsAny<BlobUploadOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(StorageError(409, "LeaseIdMissing"));
        var error = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.CreateFolderAsync("account", "Folder"));
        Assert.Equal("LeaseIdMissing", error.ErrorCode);
    }

    [Fact]
    public async Task FolderDeletionIsScopedAndIncludesDescendantsAndMarkers()
    {
        using var fixture = new StorageFixture();
        fixture.Put("account/Folder/.folder");
        fixture.Put("account/Folder/one.pdf");
        fixture.Put("account/Folder/Child/two.pdf");
        fixture.Put("account/FolderOther/keep.pdf");
        Assert.True(await fixture.Service.DeleteFolderAsync("account", "Folder"));
        Assert.Equal("account/FolderOther/keep.pdf", Assert.Single(fixture.Data).Key);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.DeleteFolderAsync("account", ""));
        Assert.Single(fixture.Data);
    }

    [Fact]
    public async Task FindFoldersUsesCaseSensitiveNamesAndCaseInsensitiveNormalizedGuids()
    {
        using var fixture = new StorageFixture();
        fixture.Put($"account/Company_{GuidSuffix.ToLowerInvariant()}/.folder");
        fixture.Put("account/Other/.folder");
        var matches = await fixture.Service.FindFoldersAsync("account", "Company", GuidText);
        Assert.Equal("Company_" + GuidSuffix.ToLowerInvariant(), Assert.Single(matches).Name);
        Assert.Empty(await fixture.Service.FindFoldersAsync("account", "company", GuidText));
    }

    [Fact]
    public async Task GuidLookupPrefersMostFilesThenMostSubfolders()
    {
        using var fixture = new StorageFixture();
        var a = $"account/A_{GuidSuffix}";
        var b = $"account/B_{GuidSuffix}";
        fixture.Put(a + "/.folder");
        fixture.Put(b + "/.folder");
        fixture.Put(b + "/file.pdf");
        Assert.Equal("/" + b, Assert.Single(await fixture.Service.FindFolderOneAsync("account", GuidText)).ServerRelativeUrl);
        fixture.Put(a + "/file.pdf");
        fixture.Put(a + "/child/.folder");
        Assert.Equal("/" + a, Assert.Single(await fixture.Service.FindFolderOneAsync("account", GuidText)).ServerRelativeUrl);
        var third = await fixture.Service.FindFolderThreeAsync("/account", "ignored label", GuidText);
        Assert.Equal("/" + a, Assert.Single(third).ServerRelativeUrl);
    }

    [Fact]
    public async Task FolderByUrlAndExactChildLookupRoundTrip()
    {
        using var fixture = new StorageFixture();
        await fixture.Service.CreateFolderByRelativeUrlAsync("/sites/legacy/account/Parent/My%20Folder");
        var child = Assert.Single(await fixture.Service.FindFolderTwoAsync("/account/Parent", "My Folder"));
        Assert.Equal("/account/Parent/My Folder", child.ServerRelativeUrl);
        Assert.Empty(await fixture.Service.FindFolderTwoAsync("/account/Parent", "My"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task EnsureFolderPathCreatesOneToThreeLevelsAndReusesGuidMatches(int levels)
    {
        using var fixture = new StorageFixture();
        var segments = new[]
        {
            new BlobFolderSegment { FolderNameSegment = "Company", FolderGuidSegment = GuidText },
            new BlobFolderSegment { FolderName = "Documents" },
            new BlobFolderSegment { FolderNameSegment = "Case", FolderGuidSegment = GuidText }
        }.Take(levels).ToArray();
        var expected = "/account/Company_" + GuidSuffix;
        if (levels > 1) expected += "/Documents";
        if (levels > 2) expected += "/Case_" + GuidSuffix;
        Assert.Equal(expected, await fixture.Service.EnsureFolderPathAsync("account", segments));
        segments[0] = new BlobFolderSegment { FolderNameSegment = "Renamed company", FolderGuidSegment = GuidText };
        Assert.Equal(expected, await fixture.Service.EnsureFolderPathAsync("account", segments));
        Assert.Equal(levels, fixture.Data.Count);
    }

    [Fact]
    public async Task NestedUploadHonors160CharacterBudgetAfterEnsuringFolderPath()
    {
        using var fixture = new StorageFixture();
        var segments = new[]
        {
            new BlobFolderSegment { FolderName = "Company" },
            new BlobFolderSegment { FolderName = "Documents" },
            new BlobFolderSegment { FolderNameSegment = new string('x', 120), FolderGuidSegment = GuidText }
        };
        var serverRelativeUrl = await fixture.Service.EnsureFolderPathAsync("account", segments);
        var folderName = serverRelativeUrl["/account/".Length..];
        var fileName = await fixture.Service.UploadFileAsync(
            "account", folderName, new string('f', 100) + ".pdf", new byte[] { 7 }, "application/pdf");
        Assert.Equal(160, (serverRelativeUrl + "/" + fileName).Length);
        Assert.EndsWith("_" + GuidSuffix, serverRelativeUrl);
        Assert.EndsWith(".pdf", fileName);
        Assert.Equal(new byte[] { 7 }, await fixture.Service.DownloadFileAsync(serverRelativeUrl + "/" + fileName));
    }

    [Fact]
    public async Task InvalidFolderRequestsFailBeforeWriting()
    {
        using var fixture = new StorageFixture();
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.EnsureFolderPathAsync("account", Array.Empty<BlobFolderSegment>()));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.EnsureFolderPathAsync("account",
            Enumerable.Repeat(new BlobFolderSegment { FolderName = "Folder" }, 4).ToArray()));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => fixture.Service.EnsureFolderPathAsync("account", new[]
        {
            new BlobFolderSegment { FolderName = "Valid" }, new BlobFolderSegment { FolderNameSegment = "Missing guid" }
        }));
        Assert.Empty(fixture.Data);
    }

    [Fact]
    public async Task CancellationIsPropagatedAndDoesNotProduceSuccess()
    {
        using var fixture = new StorageFixture();
        using var source = new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.UploadFileAsync("account", "Folder", "file.txt",
            new byte[] { 1 }, "text/plain", source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.CreateFolderAsync("account", "Folder", source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.DeleteFolderAsync("account", "Folder", source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.FolderExistsAsync("account", "Folder", source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.FindFoldersAsync("account", cancellationToken: source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.GetFileDetailsListInFolderAsync("account", "Folder", cancellationToken: source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.DownloadFileAsync("/account/Folder/file.txt", source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.FileExistsAsync("/account/Folder/file.txt", source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.DeleteFileAsync("/account/Folder/file.txt", source.Token));
        Assert.Empty(fixture.Data);
        fixture.Container.Verify(c => c.GetBlobClient(It.IsAny<string>()), Times.Never);
        fixture.Container.Verify(c => c.GetBlobsAsync(It.IsAny<BlobTraits>(), It.IsAny<BlobStates>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        fixture.Container.Verify(c => c.GetBlobsByHierarchyAsync(It.IsAny<BlobTraits>(), It.IsAny<BlobStates>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StorageOperationsForwardCancellationToken()
    {
        using var fixture = new StorageFixture();
        using var source = new CancellationTokenSource();
        var token = source.Token;
        await fixture.Service.UploadFileAsync("account", "Folder", "file.txt", new byte[] { 1 }, "text/plain", token);
        await fixture.Service.FileExistsAsync("/account/Folder/file.txt", token);
        await fixture.Service.DownloadFileAsync("/account/Folder/file.txt", token);
        await fixture.Service.FolderExistsAsync("account", "Folder", token);
        await fixture.Service.GetFileDetailsListInFolderAsync("account", "Folder", cancellationToken: token);
        await fixture.Service.DeleteFileAsync("/account/Folder/file.txt", token);

        fixture.Blob("account/Folder/.folder").Verify(b => b.UploadAsync(It.IsAny<Stream>(), It.IsAny<BlobUploadOptions>(), token), Times.Once);
        var file = fixture.Blob("account/Folder/file.txt");
        file.Verify(b => b.UploadAsync(It.IsAny<Stream>(), It.IsAny<BlobUploadOptions>(), token), Times.Once);
        file.Verify(b => b.GetPropertiesAsync(It.IsAny<BlobRequestConditions>(), token), Times.Exactly(2));
        file.Verify(b => b.DownloadContentAsync(token), Times.Once);
        file.Verify(b => b.DeleteAsync(It.IsAny<DeleteSnapshotsOption>(), It.IsAny<BlobRequestConditions>(), token), Times.Once);
        fixture.Container.Verify(c => c.GetBlobsAsync(BlobTraits.None, BlobStates.None, "account/Folder/", token), Times.Once);
        fixture.Container.Verify(c => c.GetBlobsByHierarchyAsync(BlobTraits.None, BlobStates.None, "/", "account/Folder/", token), Times.Once);
    }

    private static RequestFailedException StorageError(int status, string code) => new(status, "Storage request failed", code, null);

    private sealed class StorageFixture : IDisposable
    {
        public static readonly DateTimeOffset Created = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public sealed record StoredBlob(byte[] Bytes, string ContentType, Dictionary<string, string> Metadata, ETag ETag);
        public Dictionary<string, StoredBlob> Data { get; } = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Mock<BlobClient>> _blobs = new(StringComparer.Ordinal);
        private int _version;
        public Action<string>? BeforeUpload { get; set; }
        public Mock<BlobContainerClient> Container { get; } = new();
        public AzureBlobStorageService Service { get; }

        public StorageFixture()
        {
            var containerName = "documents-test";
            var client = new Mock<BlobServiceClient>();
            client.Setup(c => c.GetBlobContainerClient(containerName)).Returns(Container.Object);
            Container.Setup(c => c.GetBlobClient(It.IsAny<string>())).Returns((string name) => Blob(name).Object);
            Container.Setup(c => c.GetBlobsAsync(It.IsAny<BlobTraits>(), It.IsAny<BlobStates>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns((BlobTraits traits, BlobStates states, string prefix, CancellationToken token) =>
                {
                    token.ThrowIfCancellationRequested();
                    return Pages(Data.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).Select(Item).ToArray());
                });
            Container.Setup(c => c.GetBlobsByHierarchyAsync(It.IsAny<BlobTraits>(), It.IsAny<BlobStates>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns((BlobTraits traits, BlobStates states, string delimiter, string prefix, CancellationToken token) =>
                {
                    token.ThrowIfCancellationRequested();
                    var items = new List<BlobHierarchyItem>();
                    var directories = new SortedSet<string>(StringComparer.Ordinal);
                    foreach (var key in Data.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal))
                    {
                        var slash = key.IndexOf(delimiter, prefix.Length, StringComparison.Ordinal);
                        if (slash < 0) items.Add(BlobsModelFactory.BlobHierarchyItem(null, Item(key)));
                        else directories.Add(key[..(slash + 1)]);
                    }
                    items.AddRange(directories.Select(d => BlobsModelFactory.BlobHierarchyItem(d, null)));
                    return Pages(items.ToArray());
                });
            Service = new AzureBlobStorageService(client.Object, Options.Create(new AzureBlobStorageOptions
            {
                ContainerName = containerName,
                ConnectionString = "UseDevelopmentStorage=true"
            }), NullLogger<AzureBlobStorageService>.Instance);
        }

        public void Put(string name, byte[]? bytes = null, IDictionary<string, string>? metadata = null)
            => Data[name] = new StoredBlob(bytes ?? Array.Empty<byte>(), "application/pdf",
                new Dictionary<string, string>(metadata ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase), NextETag());

        private ETag NextETag() => new($"\"{++_version}\"");

        public Mock<BlobClient> Blob(string name)
        {
            if (_blobs.TryGetValue(name, out var existing)) return existing;
            var blob = new Mock<BlobClient>();
            blob.Setup(b => b.UploadAsync(It.IsAny<Stream>(), It.IsAny<BlobUploadOptions>(), It.IsAny<CancellationToken>()))
                .Returns(async (Stream data, BlobUploadOptions options, CancellationToken token) =>
                {
                    token.ThrowIfCancellationRequested();
                    BeforeUpload?.Invoke(name);
                    if (options.Conditions?.IfNoneMatch == ETag.All && Data.ContainsKey(name)) throw StorageError(412, "ConditionNotMet");
                    if (options.Conditions?.IfMatch is ETag expected && (!Data.TryGetValue(name, out var current) || current.ETag != expected))
                        throw StorageError(412, "ConditionNotMet");
                    using var copy = new MemoryStream();
                    await data.CopyToAsync(copy, token);
                    Data[name] = new StoredBlob(copy.ToArray(), options.HttpHeaders.ContentType,
                        new Dictionary<string, string>(options.Metadata ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase), NextETag());
                    return Response.FromValue<BlobContentInfo>(null!, Mock.Of<Response>());
                });
            blob.Setup(b => b.GetPropertiesAsync(It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
                .Returns((BlobRequestConditions conditions, CancellationToken token) =>
                {
                    token.ThrowIfCancellationRequested();
                    if (!Data.TryGetValue(name, out var stored)) throw StorageError(404, "BlobNotFound");
                    return Task.FromResult(Response.FromValue(BlobsModelFactory.BlobProperties(contentLength: stored.Bytes.LongLength,
                        contentType: stored.ContentType, createdOn: Created, lastModified: Created, eTag: stored.ETag,
                        metadata: new Dictionary<string, string>(stored.Metadata, StringComparer.OrdinalIgnoreCase)), Mock.Of<Response>()));
                });
            blob.Setup(b => b.DownloadContentAsync(It.IsAny<CancellationToken>()))
                .Returns((CancellationToken token) =>
                {
                    token.ThrowIfCancellationRequested();
                    if (!Data.TryGetValue(name, out var stored)) throw StorageError(404, "BlobNotFound");
                    return Task.FromResult(Response.FromValue(BlobsModelFactory.BlobDownloadResult(content: BinaryData.FromBytes(stored.Bytes)), Mock.Of<Response>()));
                });
            blob.Setup(b => b.DeleteAsync(It.IsAny<DeleteSnapshotsOption>(), It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
                .Returns((DeleteSnapshotsOption snapshots, BlobRequestConditions conditions, CancellationToken token) =>
                {
                    token.ThrowIfCancellationRequested();
                    if (!Data.Remove(name)) throw StorageError(404, "BlobNotFound");
                    return Task.FromResult(Mock.Of<Response>());
                });
            _blobs.Add(name, blob);
            return blob;
        }

        private BlobItem Item(string key) => BlobsModelFactory.BlobItem(name: key,
            properties: BlobsModelFactory.BlobItemProperties(accessTierInferred: false, contentLength: Data[key].Bytes.LongLength,
                contentType: Data[key].ContentType, createdOn: Created, lastModified: Created));

        private static AsyncPageable<T> Pages<T>(T[] items) where T : notnull
            => AsyncPageable<T>.FromPages(items.Chunk(2).Select((chunk, index) =>
                Page<T>.FromValues(chunk, (index + 1) * 2 < items.Length ? "next" : null, Mock.Of<Response>())));

        public void Dispose() => Container.Verify(c => c.CreateIfNotExistsAsync(
            It.IsAny<PublicAccessType>(), It.IsAny<IDictionary<string, string>>(),
            It.IsAny<BlobContainerEncryptionScopeOptions>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
