using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Threading.Tasks;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Models;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services.Interfaces;
using FolderItem = Gov.Lclb.Cllb.Interfaces.FolderItem;
using ISharePointFileManager = Gov.Lclb.Cllb.Interfaces.ISharePointFileManager;
using SharePointFileDetailsList = Gov.Lclb.Cllb.Interfaces.SharePointFileDetailsList;
using Gov.Lclb.Cllb.Services.FileManager;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace FileManagerService.Tests;

public class FileManagerServiceTests
{
    private const string TokenSecret = "unit-test-secret-key-that-is-at-least-32-bytes-long";
    private static readonly ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(_ => { });

    [Fact]
    public async Task DisabledIntegrationReturnsDeterministicRepliesAcrossRpcMethods()
    {
        // Arrange
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        sharePoint
            .Setup(manager => manager.UploadFile2(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<string>()))
            .ReturnsAsync("uploaded.txt");

        azureBlobStorage
            .Setup(manager => manager.GetFileDetailsListInFolderAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ReturnsAsync(Array.Empty<BlobFileDetails>());

        var service = CreateService(sharePoint, disabled: true, azureBlobStorage: azureBlobStorage);

        Assert.Equal(ResultStatus.Success, (await service.CreateFolder(new CreateFolderRequest(), null)).ResultStatus);
        Assert.Equal(FileExistStatus.Exist, (await service.FileExists(new FileExistsRequest(), null)).ResultStatus);
        Assert.Equal(ResultStatus.Success, (await service.DeleteFile(new DeleteFileRequest(), null)).ResultStatus);

        var download = await service.DownloadFile(new DownloadFileRequest(), null);
        Assert.Equal(ResultStatus.Success, download.ResultStatus);
        Assert.Empty(download.Data);

        var upload = await service.UploadFile(new UploadFileRequest { FileName = "source.txt" }, null);
        Assert.Equal(ResultStatus.Success, upload.ResultStatus);
        Assert.Equal("source.txt", upload.FileName);

        var folderFiles = await service.FolderFiles(
            new FolderFilesRequest { EntityName = "account", FolderName = "folder", DocumentType = "invoice" },
            null
        );
        Assert.Equal(ResultStatus.Success, folderFiles.ResultStatus);
        Assert.Empty(folderFiles.Files);

        azureBlobStorage.Verify(
            manager => manager.GetFileDetailsListInFolderAsync(
                "account",
                "folder",
                "invoice",
                It.IsAny<System.Threading.CancellationToken>()
            ),
            Times.Once
        );

        var truncated = await service.GetTruncatedFilename(new TruncatedFilenameRequest { FileName = "source.txt" }, null);
        Assert.Equal(ResultStatus.Success, truncated.ResultStatus);
        Assert.Equal("source.txt", truncated.FileName);

        var folderPath = await service.EnsureFolderPath(
            new EnsureFolderPathRequest { EntityName = "account", FolderPath = { new FolderSegment { FolderName = "folder" } } },
            null
        );
        Assert.Equal(ResultStatus.Success, folderPath.ResultStatus);
        Assert.Equal("/account/folder", folderPath.ServerRelativeUrl);

        var pathUpload = await service.UploadFileWithFolderPath(
            new UploadFileWithFolderPathRequest
            {
                EntityName = "account",
                FolderPath = { new FolderSegment { FolderName = "folder" } },
                FileName = "uploaded.txt",
                ContentType = "text/plain",
                Data = ByteString.CopyFromUtf8("content"),
            },
            null
        );
        Assert.Equal(ResultStatus.Success, pathUpload.ResultStatus);
        Assert.Equal("uploaded.txt", pathUpload.FileName);
        Assert.Equal("/account/folder", pathUpload.ServerRelativeUrl);

        sharePoint.Verify(manager => manager.UploadFile2("/account/folder", "uploaded.txt", It.IsAny<byte[]>(), "text/plain"), Times.Once);
        sharePoint.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CreateFolderCreatesMissingFolderAndReturnsSuccess()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage.SetupSequence(manager => manager.FolderExistsAsync("account", "folder", It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync(false)
            .ReturnsAsync(true);
        azureBlobStorage.Setup(manager => manager.CreateFolderAsync("account", "folder", It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync(new BlobFolderItem { Name = "folder", ServerRelativeUrl = "/account/folder" });
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

        var reply = await service.CreateFolder(new CreateFolderRequest { EntityName = "account", FolderName = "folder" }, null);

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        azureBlobStorage.Verify(manager => manager.FolderExistsAsync("account", "folder", It.IsAny<System.Threading.CancellationToken>()), Times.Exactly(2));
        azureBlobStorage.Verify(manager => manager.CreateFolderAsync("account", "folder", It.IsAny<System.Threading.CancellationToken>()), Times.Once);
        azureBlobStorage.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FileExistsMatchesEncodedSharePointUrlToDecodedRequest()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint
            .Setup(manager => manager.GetFileDetailsListInFolder(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new List<SharePointFileDetailsList>
            {
                new() { ServerRelativeUrl = "/library/folder/a%20b.pdf" },
            });
        var service = CreateService(sharePoint);

        var reply = await service.FileExists(
            new FileExistsRequest { EntityName = "account", FolderName = "folder", ServerRelativeUrl = "/library/folder/a b.pdf" },
            null
        );

        Assert.Equal(FileExistStatus.Exist, reply.ResultStatus);
    }

    [Fact]
    public async Task DeleteFileReturnsFailureWhenSharePointReportsNotDeleted()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.DeleteFile("/library/file.txt")).ReturnsAsync(false);
        var service = CreateService(sharePoint);

        var reply = await service.DeleteFile(new DeleteFileRequest { ServerRelativeUrl = "/library/file.txt" }, null);

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
    }

    [Fact]
    public async Task DownloadFileReturnsAzureBlobBytes()
    {
        var expected = new byte[] { 1, 2, 3, 4 };
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage.Setup(manager => manager.DownloadFileAsync("/library/file.bin", It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync(expected);
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

        var reply = await service.DownloadFile(new DownloadFileRequest { ServerRelativeUrl = "/library/file.bin" }, null);

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal(expected, reply.Data.ToByteArray());
        azureBlobStorage.Verify(manager => manager.DownloadFileAsync("/library/file.bin", It.IsAny<System.Threading.CancellationToken>()), Times.Once);
        sharePoint.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadFileForwardsContentAndReturnsCreatedFilename()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.DocumentLibraryExists(It.IsAny<string>())).ReturnsAsync(true);
        sharePoint.Setup(manager => manager.AddFile(It.IsAny<string>(), It.IsAny<string>(), "original.txt", It.IsAny<byte[]>(), "text/plain"))
            .ReturnsAsync("stored.txt");
        var service = CreateService(sharePoint);
        var bytes = Encoding.UTF8.GetBytes("file content");

        var reply = await service.UploadFile(
            new UploadFileRequest
            {
                EntityName = "account",
                FileName = "original.txt",
                ContentType = "text/plain",
                Data = ByteString.CopyFrom(bytes),
            },
            null
        );

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("stored.txt", reply.FileName);
        sharePoint.Verify(manager => manager.AddFile(It.IsAny<string>(), "", "original.txt", bytes, "text/plain"), Times.Once);
    }

    [Fact]
    public async Task UploadFileEnsuresMultiLevelPathBeforeAddingFile()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.DocumentLibraryExists(It.IsAny<string>())).ReturnsAsync(true);
        sharePoint.Setup(manager => manager.FindFolderOne("account", It.IsAny<string>()))
            .ReturnsAsync(new List<FolderItem> { new() { ServerRelativeUrl = "/library/one" } });
        sharePoint.Setup(manager => manager.FindFolderTwo("/library/one", "two"))
            .ReturnsAsync(new List<FolderItem> { new() { ServerRelativeUrl = "/library/one/two" } });
        sharePoint.Setup(manager => manager.AddFile(It.IsAny<string>(), "one/two", "file.txt", It.IsAny<byte[]>(), "text/plain"))
            .ReturnsAsync("file.txt");
        var service = CreateService(sharePoint);

        var reply = await service.UploadFile(
            new UploadFileRequest
            {
                EntityName = "account",
                FolderName = "one/two",
                FileName = "file.txt",
                ContentType = "text/plain",
                Data = ByteString.CopyFromUtf8("content"),
            },
            null
        );

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("file.txt", reply.FileName);
        sharePoint.Verify(manager => manager.FindFolderTwo("/library/one", "two"), Times.Once);
        sharePoint.Verify(manager => manager.AddFile(It.IsAny<string>(), "one/two", "file.txt", It.IsAny<byte[]>(), "text/plain"), Times.Once);
    }

    [Fact]
    public async Task FolderFilesMapsAzureBlobDetailsToGrpcItems()
    {
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        var created = DateTimeOffset.Parse("2025-01-02T03:04:05-07:00");
        var modified = DateTimeOffset.Parse("2025-01-03T03:04:05+02:00");
        azureBlobStorage
            .Setup(manager => manager.GetFileDetailsListInFolderAsync(
                "account",
                "686773fd-5655-f111-bec7-7ced8d0504da",
                "invoice",
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ReturnsAsync(new List<BlobFileDetails>
            {
                new()
                {
                    Name = "invoice.pdf",
                    DocumentType = "invoice",
                    ServerRelativeUrl = "/account/686773fd-5655-f111-bec7-7ced8d0504da/invoice.pdf",
                    Size = 42,
                    TimeCreated = created,
                    TimeLastModified = modified,
                },
            });
        var service = CreateService(new Mock<ISharePointFileManager>(), azureBlobStorage: azureBlobStorage);

        var reply = await service.FolderFiles(
            new FolderFilesRequest { EntityName = "account", FolderName = "686773fd-5655-f111-bec7-7ced8d0504da", DocumentType = "invoice" },
            null
        );

        var file = Assert.Single(reply.Files);
        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("invoice.pdf", file.Name);
        Assert.Equal("invoice", file.DocumentType);
        Assert.Equal(42, file.Size);
        Assert.Equal("/account/686773fd-5655-f111-bec7-7ced8d0504da/invoice.pdf", file.ServerRelativeUrl);
        Assert.Equal(Timestamp.FromDateTimeOffset(created), file.TimeCreated);
        Assert.Equal(Timestamp.FromDateTimeOffset(modified), file.TimeLastModified);
        azureBlobStorage.Verify(manager => manager.GetFileDetailsListInFolderAsync("account", "686773fd-5655-f111-bec7-7ced8d0504da", "invoice", It.IsAny<System.Threading.CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FolderFilesReturnsSuccessForEmptyAzureBlobListing()
    {
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage
            .Setup(manager => manager.GetFileDetailsListInFolderAsync(
                "account",
                "folder",
                "invoice",
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ReturnsAsync(Array.Empty<BlobFileDetails>());
        var service = CreateService(new Mock<ISharePointFileManager>(), azureBlobStorage: azureBlobStorage);

        var reply = await service.FolderFiles(
            new FolderFilesRequest { EntityName = "account", FolderName = "folder", DocumentType = "invoice" },
            null
        );

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Empty(reply.Files);
    }

    [Fact]
    public async Task FolderFilesLeavesTimestampsUnsetWhenAzureBlobDetailsOmitThem()
    {
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage
            .Setup(manager => manager.GetFileDetailsListInFolderAsync(
                "account",
                "folder",
                "invoice",
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ReturnsAsync(new List<BlobFileDetails>
            {
                new()
                {
                    Name = "invoice.pdf",
                    DocumentType = "invoice",
                    ServerRelativeUrl = "/account/folder/invoice.pdf",
                    Size = 42,
                },
            });
        var service = CreateService(new Mock<ISharePointFileManager>(), azureBlobStorage: azureBlobStorage);

        var reply = await service.FolderFiles(
            new FolderFilesRequest { EntityName = "account", FolderName = "folder", DocumentType = "invoice" },
            null
        );

        var file = Assert.Single(reply.Files);
        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Null(file.TimeCreated);
        Assert.Null(file.TimeLastModified);
    }

    [Fact]
    public async Task FolderFilesReturnsFailureWhenAzureBlobListingThrows()
    {
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage
            .Setup(manager => manager.GetFileDetailsListInFolderAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ThrowsAsync(new InvalidOperationException("Blob listing failed."));
        var service = CreateService(new Mock<ISharePointFileManager>(), azureBlobStorage: azureBlobStorage);

        var reply = await service.FolderFiles(
            new FolderFilesRequest { EntityName = "account", FolderName = "folder", DocumentType = "invoice" },
            null
        );

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
        Assert.Contains("Azure Blob Storage", reply.ErrorDetail);
    }

    [Fact]
    public async Task GetTokenCreatesJwtWithConfiguredIssuerAndAudienceForValidSecret()
    {
        var service = CreateService(new Mock<ISharePointFileManager>());

        var reply = await service.GetToken(new TokenRequest { Secret = TokenSecret }, null);

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(reply.Token);
        Assert.Equal("unit-test-issuer", token.Issuer);
        Assert.Contains("unit-test-audience", token.Audiences);
        Assert.True(token.ValidTo > DateTime.UtcNow.AddYears(4));
    }

    [Fact]
    public async Task GetTokenRejectsInvalidSecret()
    {
        var service = CreateService(new Mock<ISharePointFileManager>());

        var reply = await service.GetToken(new TokenRequest { Secret = "incorrect" }, null);

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
        Assert.Empty(reply.Token);
        Assert.Contains("Invalid Secret", reply.ErrorDetail);
    }

    [Fact]
    public async Task GetTruncatedFilenameReturnsSharePointValue()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.GetTruncatedFileName("long-name.txt", It.IsAny<string>(), "folder"))
            .Returns("short.txt");
        var service = CreateService(sharePoint);

        var reply = await service.GetTruncatedFilename(
            new TruncatedFilenameRequest { EntityName = "account", FolderName = "folder", FileName = "long-name.txt" },
            null
        );

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("short.txt", reply.FileName);
    }

    [Fact]
    public async Task EnsureFolderPathReturnsExistingFolderPath()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.DocumentLibraryExists(It.IsAny<string>())).ReturnsAsync(true);
        sharePoint.Setup(manager => manager.FindFolderOne("account", It.IsAny<string>()))
            .ReturnsAsync(new List<FolderItem> { new() { Name = "folder", ServerRelativeUrl = "/library/folder" } });
        var service = CreateService(sharePoint);

        var reply = await service.EnsureFolderPath(
            new EnsureFolderPathRequest { EntityName = "account", FolderPath = { new FolderSegment { FolderName = "folder" } } },
            null
        );

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("/library/folder", reply.ServerRelativeUrl);
    }

    [Fact]
    public async Task EnsureFolderPathRejectsMissingEntityBeforeSharePointCalls()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var service = CreateService(sharePoint);

        var reply = await service.EnsureFolderPath(
            new EnsureFolderPathRequest { FolderPath = { new FolderSegment { FolderName = "folder" } } },
            null
        );

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
        Assert.Equal("EntityName is required", reply.ErrorDetail);
        sharePoint.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadFileWithFolderPathEnsuresFolderAndUploadsBytes()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.DocumentLibraryExists(It.IsAny<string>())).ReturnsAsync(true);
        sharePoint.Setup(manager => manager.FindFolderOne("account", It.IsAny<string>()))
            .ReturnsAsync(new List<FolderItem> { new() { Name = "folder", ServerRelativeUrl = "/library/folder" } });
        sharePoint.Setup(manager => manager.UploadFile2("/library/folder", "file.txt", It.IsAny<byte[]>(), "text/plain"))
            .ReturnsAsync("stored.txt");
        var service = CreateService(sharePoint);
        var bytes = Encoding.UTF8.GetBytes("payload");

        var reply = await service.UploadFileWithFolderPath(
            new UploadFileWithFolderPathRequest
            {
                EntityName = "account",
                FolderPath = { new FolderSegment { FolderName = "folder" } },
                FileName = "file.txt",
                ContentType = "text/plain",
                Data = ByteString.CopyFrom(bytes),
            },
            null
        );

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("stored.txt", reply.FileName);
        Assert.Equal("/library/folder", reply.ServerRelativeUrl);
        sharePoint.Verify(manager => manager.UploadFile2("/library/folder", "file.txt", bytes, "text/plain"), Times.Once);
    }

    [Theory]
    [InlineData(2, "/library/level1/level2")]
    [InlineData(3, "/library/level1/level2/level3")]
    public async Task EnsureFolderPathSupportsNestedExistingPaths(int segmentCount, string expectedPath)
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.DocumentLibraryExists(It.IsAny<string>())).ReturnsAsync(true);
        sharePoint.Setup(manager => manager.FindFolderOne("account", It.IsAny<string>()))
            .ReturnsAsync(new List<FolderItem> { new() { ServerRelativeUrl = "/library/level1" } });
        sharePoint.Setup(manager => manager.FindFolderTwo("/library/level1", It.IsAny<string>()))
            .ReturnsAsync(new List<FolderItem> { new() { ServerRelativeUrl = "/library/level1/level2" } });
        sharePoint.Setup(manager => manager.FindFolderThree("/library/level1/level2", It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new List<FolderItem> { new() { ServerRelativeUrl = "/library/level1/level2/level3" } });
        var service = CreateService(sharePoint);
        var request = new EnsureFolderPathRequest { EntityName = "account" };
        for (var index = 1; index <= segmentCount; index++)
        {
            request.FolderPath.Add(new FolderSegment { FolderName = $"level{index}" });
        }

        var reply = await service.EnsureFolderPath(request, null);

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal(expectedPath, reply.ServerRelativeUrl);
    }

    [Fact]
    public async Task FileExistsConvertsSharePointFailureToErrorReply()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.GetFileDetailsListInFolder(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new InvalidOperationException("failed"));
        var service = CreateService(sharePoint);

        var reply = await service.FileExists(new FileExistsRequest { EntityName = "account" }, null);

        Assert.Equal(FileExistStatus.Error, reply.ResultStatus);
        Assert.Contains("Error determining if file exists", reply.ErrorDetail);
    }

    [Fact]
    public async Task DownloadFileReturnsFailureForNullAzureBlobContent()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage.Setup(manager => manager.DownloadFileAsync("/library/file.bin", It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync((byte[])null);
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

        var reply = await service.DownloadFile(new DownloadFileRequest { ServerRelativeUrl = "/library/file.bin" }, null);

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
        azureBlobStorage.Verify(manager => manager.DownloadFileAsync("/library/file.bin", It.IsAny<System.Threading.CancellationToken>()), Times.Once);
        sharePoint.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadFileConvertsSharePointFailureToFailureReply()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.DocumentLibraryExists(It.IsAny<string>())).ReturnsAsync(true);
        sharePoint.Setup(manager => manager.AddFile(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<string>()))
            .ThrowsAsync(new InvalidOperationException("failed"));
        var service = CreateService(sharePoint);

        var reply = await service.UploadFile(
            new UploadFileRequest { EntityName = "account", FileName = "file.txt", Data = ByteString.CopyFromUtf8("content") },
            null
        );

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
        Assert.Contains("ERROR in uploading file", reply.ErrorDetail);
    }

    [Fact]
    public async Task GetTruncatedFilenameConvertsSharePointFailureToFailureReply()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        sharePoint.Setup(manager => manager.GetTruncatedFileName(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Throws(new Gov.Lclb.Cllb.Interfaces.SharePointRestException("failed"));
        var service = CreateService(sharePoint);

        var reply = await service.GetTruncatedFilename(new TruncatedFilenameRequest { FileName = "file.txt" }, null);

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
        Assert.Contains("ERROR in getting truncated filename", reply.ErrorDetail);
    }

    [Fact]
    public void FolderSegmentValidationRejectsEmptyIdentifiers()
    {
        var service = CreateService(new Mock<ISharePointFileManager>());

        var reply = service._validateFolderSegment(new FolderSegment(), 0);

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
        Assert.Contains("must have at least one", reply.ErrorDetail);
    }

    [Fact]
    public void FolderNameBuilderSanitizesGuidAndHonorsLengthLimit()
    {
        var service = CreateService(new Mock<ISharePointFileManager>());

        var folderName = service._buildFolderNameFromSegment("a long folder name", " ab-cd ", maxSegmentLength: 12);

        Assert.Equal("a long _ABCD", folderName);
        Assert.Equal(12, folderName.Length);
    }

    private static Gov.Lclb.Cllb.Services.FileManager.FileManagerService CreateService(
        Mock<ISharePointFileManager> sharePoint,
        bool disabled = false,
        Mock<IAzureBlobStorageService>? azureBlobStorage = null
    )
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["DISABLE_SHAREPOINT_INTEGRATION"] = disabled ? "true" : "false",
                ["JWT_TOKEN_KEY"] = TokenSecret,
                ["JWT_VALID_ISSUER"] = "unit-test-issuer",
                ["JWT_VALID_AUDIENCE"] = "unit-test-audience",
            })
            .Build();

        return new Gov.Lclb.Cllb.Services.FileManager.FileManagerService(
            configuration,
            LoggerFactory,
            () => sharePoint.Object,
            (azureBlobStorage ?? new Mock<IAzureBlobStorageService>()).Object
        );
    }
}
