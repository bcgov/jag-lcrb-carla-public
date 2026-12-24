using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services.Interfaces;
using Moq;
using Xunit;

namespace AzureBlobStorage.Tests;

public class UploadOverloadCompatibilityTests
{
    [Fact]
    public async Task LegacyOverloadsAcceptPositionalDefaultCancellationToken()
    {
        var storage = new Mock<IAzureBlobStorageService>();
        storage.Setup(s => s.UploadFileAsync("account", "folder", "file.txt", It.IsAny<byte[]>(), "text/plain", default))
            .ReturnsAsync("bytes.txt");
        storage.Setup(s => s.UploadFileAsync("account", "folder", "file.txt", It.IsAny<Stream>(), "text/plain", default))
            .ReturnsAsync("stream.txt");
        using var stream = new MemoryStream();

        var byteName = await storage.Object.UploadFileAsync("account", "folder", "file.txt", Array.Empty<byte>(), "text/plain", default);
        var streamName = await storage.Object.UploadFileAsync("account", "folder", "file.txt", stream, "text/plain", default);

        Assert.Equal("bytes.txt", byteName);
        Assert.Equal("stream.txt", streamName);
    }

}
