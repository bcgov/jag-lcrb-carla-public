using Azure.Storage.Blobs.Models;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Models;
using Moq;
using Xunit;

namespace AzureBlobStorage.Tests;

public partial class AzureBlobStorageServiceTests
{
    [Fact]
    public async Task ByteUploadStoresMetadataWithoutChangingInputOrFolderMarker()
    {
        using var fixture = new StorageFixture();
        var metadata = new Dictionary<string, string> { ["category"] = "invoice", ["source"] = "portal" };
        var data = new byte[] { 1, 2, 3 };

        var name = await fixture.Service.UploadFileAsync("account", "Folder", "file.pdf", data, "application/pdf", metadata);

        var stored = fixture.Data["account/Folder/file.pdf"];
        Assert.Equal("file.pdf", name);
        Assert.Equal(data, stored.Bytes);
        Assert.Equal("application/pdf", stored.ContentType);
        Assert.Equal(2, stored.Metadata.Count);
        Assert.Equal("invoice", stored.Metadata["category"]);
        Assert.Equal("portal", stored.Metadata["source"]);
        Assert.Empty(fixture.Data["account/Folder/.folder"].Metadata);
        Assert.Equal(2, metadata.Count);
        Assert.Equal("invoice", metadata["category"]);
    }

    [Fact]
    public async Task StreamUploadMergesExistingMetadataCaseInsensitivelyAndLeavesStreamOpen()
    {
        using var fixture = new StorageFixture();
        fixture.Put("account/Folder/file.txt", new byte[] { 1 }, new Dictionary<string, string>
        {
            ["Owner"] = "old", ["keep"] = "original"
        });
        using var stream = new MemoryStream(new byte[] { 2, 3 });
        var metadata = new Dictionary<string, string> { ["owner"] = "new", ["added"] = "value" };

        var name = await fixture.Service.UploadFileAsync("account", "Folder", "file.txt", stream, "text/plain", metadata);

        var stored = fixture.Data["account/Folder/file.txt"];
        Assert.Equal("file.txt", name);
        Assert.True(stream.CanRead);
        Assert.Equal(new byte[] { 2, 3 }, stored.Bytes);
        Assert.Equal("text/plain", stored.ContentType);
        Assert.Equal(3, stored.Metadata.Count);
        Assert.Equal("new", stored.Metadata["OWNER"]);
        Assert.Equal("original", stored.Metadata["keep"]);
        Assert.Equal("value", stored.Metadata["added"]);
        Assert.Equal(2, metadata.Count);
        Assert.Equal("new", metadata["owner"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task UploadWithoutMetadataPreservesExistingMetadata(int mode)
    {
        using var fixture = new StorageFixture();
        fixture.Put("account/Folder/file.txt", metadata: new Dictionary<string, string> { ["existing"] = "value" });

        if (mode == 0)
            await fixture.Service.UploadFileAsync("account", "Folder", "file.txt", new byte[] { 5 }, "text/plain", default);
        else if (mode == 1)
            await fixture.Service.UploadFileAsync("account", "Folder", "file.txt", new byte[] { 5 }, "text/plain", (IReadOnlyDictionary<string, string>?)null);
        else
            await fixture.Service.UploadFileAsync("account", "Folder", "file.txt", new byte[] { 5 }, "text/plain", new Dictionary<string, string>());

        Assert.Equal(new byte[] { 5 }, fixture.Data["account/Folder/file.txt"].Bytes);
        Assert.Equal("value", Assert.Single(fixture.Data["account/Folder/file.txt"].Metadata).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadRejectsConcurrentCreationOrUpdateWithoutOverwritingIt(bool initiallyExists)
    {
        using var fixture = new StorageFixture();
        const string key = "account/Folder/file.txt";
        if (initiallyExists) fixture.Put(key, new byte[] { 1 }, new Dictionary<string, string> { ["existing"] = "old" });
        fixture.BeforeUpload = name =>
        {
            if (name == key)
                fixture.Put(key, new byte[] { 9 }, new Dictionary<string, string> { ["concurrent"] = "preserved" });
        };

        var error = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.UploadFileAsync(
            "account", "Folder", "file.txt", new byte[] { 2 }, "text/plain", new Dictionary<string, string> { ["new"] = "value" }));

        Assert.Equal(412, error.Status);
        Assert.Equal("ConditionNotMet", error.ErrorCode);
        Assert.Equal(new byte[] { 9 }, fixture.Data[key].Bytes);
        Assert.Equal("preserved", Assert.Single(fixture.Data[key].Metadata).Value);
    }

    [Theory]
    [InlineData(403, "AuthorizationFailure")]
    [InlineData(404, "ContainerNotFound")]
    public async Task UploadSurfacesMetadataReadFailuresWithoutUploadingFile(int status, string code)
    {
        using var fixture = new StorageFixture();
        var blob = fixture.Blob("account/Folder/file.txt");
        blob.Setup(b => b.GetPropertiesAsync(It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(StorageError(status, code));

        var error = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.UploadFileAsync(
            "account", "Folder", "file.txt", new byte[] { 1 }, "text/plain", new Dictionary<string, string> { ["key"] = "value" }));

        Assert.Equal(status, error.Status);
        Assert.Equal(code, error.ErrorCode);
        blob.Verify(b => b.UploadAsync(It.IsAny<Stream>(), It.IsAny<BlobUploadOptions>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UploadSurfacesStorageRejectionOfInvalidMetadata()
    {
        using var fixture = new StorageFixture();
        var blob = fixture.Blob("account/Folder/file.txt");
        blob.Setup(b => b.UploadAsync(It.IsAny<Stream>(), It.IsAny<BlobUploadOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(StorageError(400, "InvalidMetadata"));

        var error = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.UploadFileAsync(
            "account", "Folder", "file.txt", new byte[] { 1 }, "text/plain", new Dictionary<string, string> { ["invalid key"] = "value" }));

        Assert.Equal(400, error.Status);
        Assert.Equal("InvalidMetadata", error.ErrorCode);
        Assert.False(fixture.Data.ContainsKey("account/Folder/file.txt"));
    }

    [Fact]
    public async Task UploadRejectsDuplicateMetadataKeysIgnoringCase()
    {
        using var fixture = new StorageFixture();
        var metadata = new Dictionary<string, string> { ["Name"] = "one", ["name"] = "two" };

        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.UploadFileAsync(
            "account", "Folder", "file.txt", new byte[] { 1 }, "text/plain", metadata));

        Assert.Empty(fixture.Data);
    }

    [Fact]
    public async Task MetadataUploadHonorsCancellation()
    {
        using var fixture = new StorageFixture();
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.UploadFileAsync(
            "account", "Folder", "file.txt", new byte[] { 1 }, "text/plain", new Dictionary<string, string> { ["key"] = "value" }, source.Token));

        Assert.Empty(fixture.Data);
    }

    [Fact]
    public async Task EnsuredFolderUploadStoresAndMergesMetadataOnFileOnly()
    {
        using var fixture = new StorageFixture();
        var segments = new[] { new BlobFolderSegment { FolderName = "Folder" } };
        var metadata = new Dictionary<string, string> { ["Owner"] = "first", ["keep"] = "original" };
        var serverRelativeUrl = await fixture.Service.EnsureFolderPathAsync("account", segments);

        var fileName = await fixture.Service.UploadFileAsync("account", "Folder", "file.txt", new byte[] { 1 }, "text/plain", metadata);
        Assert.Equal("/account/Folder", serverRelativeUrl);
        Assert.Equal("file.txt", fileName);
        Assert.Equal("first", fixture.Data["account/Folder/file.txt"].Metadata["owner"]);
        Assert.Empty(fixture.Data["account/Folder/.folder"].Metadata);

        var update = new Dictionary<string, string> { ["owner"] = "second", ["added"] = "value" };
        await fixture.Service.UploadFileAsync("account", "Folder", "file.txt", new byte[] { 2 }, "text/plain", update);

        var stored = fixture.Data["account/Folder/file.txt"];
        Assert.Equal(new byte[] { 2 }, stored.Bytes);
        Assert.Equal(3, stored.Metadata.Count);
        Assert.Equal("second", stored.Metadata["OWNER"]);
        Assert.Equal("original", stored.Metadata["keep"]);
        Assert.Equal("value", stored.Metadata["added"]);
        Assert.Equal("first", metadata["Owner"]);
        Assert.Equal(2, update.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnsuredFolderMetadataUploadRejectsConcurrentCreationOrUpdate(bool initiallyExists)
    {
        using var fixture = new StorageFixture();
        const string key = "account/Folder/file.txt";
        if (initiallyExists) fixture.Put(key, new byte[] { 1 }, new Dictionary<string, string> { ["existing"] = "old" });
        fixture.BeforeUpload = name =>
        {
            if (name == key) fixture.Put(key, new byte[] { 9 }, new Dictionary<string, string> { ["concurrent"] = "preserved" });
        };

        await fixture.Service.EnsureFolderPathAsync("account", new[] { new BlobFolderSegment { FolderName = "Folder" } });
        var error = await Assert.ThrowsAsync<AzureBlobStorageException>(() => fixture.Service.UploadFileAsync(
            "account", "Folder", "file.txt", new byte[] { 2 },
            "text/plain", new Dictionary<string, string> { ["new"] = "value" }));

        Assert.Equal(412, error.Status);
        Assert.Equal(new byte[] { 9 }, fixture.Data[key].Bytes);
        Assert.Equal("preserved", Assert.Single(fixture.Data[key].Metadata).Value);
    }

    [Fact]
    public async Task EnsuredFolderUploadHonorsCancellation()
    {
        using var fixture = new StorageFixture();
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.EnsureFolderPathAsync(
            "account", new[] { new BlobFolderSegment { FolderName = "Folder" } }, source.Token));
        Assert.Empty(fixture.Data);
    }
}
