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
using Moq.Protected;
using Xunit;

namespace FileManagerService.Tests;

public class FileManagerServiceTests
{
    private const string TokenSecret = "unit-test-secret-key-that-is-at-least-32-bytes-long";
    private static readonly ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(_ => { });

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

    [Theory]
    [InlineData(true, FileExistStatus.Exist)]
    [InlineData(false, FileExistStatus.NotExist)]
    public async Task FileExistsReturnsAzureBlobResult(bool exists, FileExistStatus expected)
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage
            .Setup(manager => manager.FileExistsInFolderAsync("account", "folder", "type", "/account/folder/type__a b.pdf", It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync(exists);
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

        var reply = await service.FileExists(
            new FileExistsRequest { EntityName = "account", FolderName = "folder", DocumentType = "type", ServerRelativeUrl = "/account/folder/type__a b.pdf" },
            null
        );

        Assert.Equal(expected, reply.ResultStatus);
        azureBlobStorage.Verify(manager => manager.FileExistsInFolderAsync("account", "folder", "type", "/account/folder/type__a b.pdf", It.IsAny<System.Threading.CancellationToken>()), Times.Once);
        sharePoint.VerifyNoOtherCalls();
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
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        var bytes = Encoding.UTF8.GetBytes("file content");
        azureBlobStorage
            .Setup(manager => manager.UploadFileAsync(
                "account",
                "",
                "original.txt",
                bytes,
                "text/plain",
                It.Is<Dictionary<string, string>>(metadata => metadata["entity_name"] == "account"),
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ReturnsAsync("stored.txt");
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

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
        azureBlobStorage.Verify(manager => manager.UploadFileAsync(
            "account",
            "",
            "original.txt",
            bytes,
            "text/plain",
            It.Is<Dictionary<string, string>>(metadata => metadata.Count == 2
                && metadata["entity_name"] == "account"
                && metadata["original_file_name"] == "original.txt"),
            It.IsAny<System.Threading.CancellationToken>()
        ), Times.Once);
        sharePoint.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadFileUploadsToMultiLevelFolderWithBlobStorage()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        var bytes = Encoding.UTF8.GetBytes("content");
        azureBlobStorage
            .Setup(manager => manager.UploadFileAsync(
                "account",
                "one/two",
                "file.txt",
                bytes,
                "text/plain",
                It.Is<Dictionary<string, string>>(metadata => metadata["entity_name"] == "account"),
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ReturnsAsync("file.txt");
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

        var reply = await service.UploadFile(
            new UploadFileRequest
            {
                EntityName = "account",
                FolderName = "one/two",
                FileName = "file.txt",
                ContentType = "text/plain",
                Data = ByteString.CopyFrom(bytes),
            },
            null
        );

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("file.txt", reply.FileName);
        azureBlobStorage.Verify(manager => manager.UploadFileAsync(
            "account",
            "one/two",
            "file.txt",
            bytes,
            "text/plain",
            It.Is<Dictionary<string, string>>(metadata => metadata.Count == 2
                && metadata["entity_name"] == "account"
                && metadata["original_file_name"] == "file.txt"
                && !metadata.ContainsKey("record_id")),
            It.IsAny<System.Threading.CancellationToken>()
        ), Times.Once);
        sharePoint.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("account", "file.txt", "folder", "account", "file.txt", null)]
    [InlineData("", "file.txt", "folder", null, "file.txt", null)]
    [InlineData(" \t", "file.txt", "folder", null, "file.txt", null)]
    [InlineData("account", "", "folder", "account", null, null)]
    [InlineData("account", " \t", "folder", "account", null, null)]
    [InlineData("account", "file.txt", "", "account", "file.txt", null)]
    [InlineData("account", "file.txt", " \t", "account", "file.txt", null)]
    [InlineData("", "", "", null, null, null)]
    [InlineData(" \t", " \t", " \t", null, null, null)]
    [InlineData(" account ", " file.txt ", " folder ", " account ", " file.txt ", null)]
    [InlineData("account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da", "account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da")]
    [InlineData("account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da/child/file.pdf", "account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da")]
    [InlineData("account", "file.txt", "/686773fd-5655-f111-bec7-7ced8d0504da/child/file.pdf", "account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da")]
    [InlineData("account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da/", "account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da")]
    [InlineData("account", "file.txt", "/686773fd-5655-f111-bec7-7ced8d0504da", "account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da")]
    [InlineData("account", "file.txt", "686773FD-5655-F111-BEC7-7CED8D0504DA/path", "account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da")]
    [InlineData("account", "file.txt", "686773fd5655f111bec77ced8d0504da/path", "account", "file.txt", "686773fd-5655-f111-bec7-7ced8d0504da")]
    [InlineData("account", "file.txt", "/", "account", "file.txt", null)]
    [InlineData("account", "file.txt", "686773fd-5655-f111-bec7-not-a-guid/path", "account", "file.txt", null)]
    [InlineData("account", "file.txt", "not-a-guid/686773fd-5655-f111-bec7-7ced8d0504da/file.pdf", "account", "file.txt", null)]
    [InlineData("account", "file.txt", "//686773fd-5655-f111-bec7-7ced8d0504da/path", "account", "file.txt", null)]
    [InlineData("account", "file.txt", "account/686773fd-5655-f111-bec7-7ced8d0504da/path", "account", "file.txt", null)]
    [InlineData("account", "file.txt", "https://example.invalid/686773fd-5655-f111-bec7-7ced8d0504da/path", "account", "file.txt", null)]
    public async Task UploadFileIncludesOnlyValidMetadataWithoutChangingRequest(
        string entityName, string fileName, string folderName,
        string expectedEntityName, string expectedFileName, string expectedRecordId)
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        var bytes = Encoding.UTF8.GetBytes("content");
        Dictionary<string, string> capturedMetadata = null;
        azureBlobStorage
            .Setup(manager => manager.UploadFileAsync(
                entityName, folderName, fileName, bytes, "text/plain",
                It.IsAny<Dictionary<string, string>>(), It.IsAny<System.Threading.CancellationToken>()))
            .Callback<string, string, string, byte[], string, Dictionary<string, string>, System.Threading.CancellationToken>(
                (_, _, _, _, _, metadata, _) => capturedMetadata = metadata)
            .ReturnsAsync("stored.txt");
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);
        var request = new UploadFileRequest
        {
            EntityName = entityName,
            FileName = fileName,
            FolderName = folderName,
            ContentType = "text/plain",
            Data = ByteString.CopyFrom(bytes),
        };
        var expectedMetadata = new Dictionary<string, string>();
        if (expectedEntityName != null) expectedMetadata.Add("entity_name", expectedEntityName);
        if (expectedFileName != null) expectedMetadata.Add("original_file_name", expectedFileName);
        if (expectedRecordId != null) expectedMetadata.Add("record_id", expectedRecordId);

        var reply = await service.UploadFile(request, null);

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("stored.txt", reply.FileName);
        Assert.NotNull(capturedMetadata);
        Assert.Equal(expectedMetadata.Count, capturedMetadata.Count);
        foreach (var entry in expectedMetadata)
        {
            Assert.True(capturedMetadata.TryGetValue(entry.Key, out var value));
            Assert.Equal(entry.Value, value);
        }
        Assert.All(capturedMetadata, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Key));
            Assert.False(string.IsNullOrWhiteSpace(entry.Value));
        });
        Assert.Equal(entityName, request.EntityName);
        Assert.Equal(fileName, request.FileName);
        Assert.Equal(folderName, request.FolderName);
        Assert.Equal("text/plain", request.ContentType);
        Assert.Equal(bytes, request.Data.ToByteArray());
        azureBlobStorage.Verify(manager => manager.UploadFileAsync(
            entityName, folderName, fileName, bytes, "text/plain",
            It.IsAny<Dictionary<string, string>>(), It.IsAny<System.Threading.CancellationToken>()), Times.Once);
        sharePoint.VerifyNoOtherCalls();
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
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage.Setup(manager => manager.EnsureFolderPathAsync(
                "account",
                It.Is<IReadOnlyList<BlobFolderSegment>>(segments =>
                    segments.Count == 1 && segments[0].FolderName == "folder"),
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ReturnsAsync("/library/folder");
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

        var reply = await service.EnsureFolderPath(
            new EnsureFolderPathRequest { EntityName = "account", FolderPath = { new FolderSegment { FolderName = "folder" } } },
            null
        );

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("/library/folder", reply.ServerRelativeUrl);
        azureBlobStorage.Verify(manager => manager.EnsureFolderPathAsync(
            "account",
            It.Is<IReadOnlyList<BlobFolderSegment>>(segments =>
                segments.Count == 1 && segments[0].FolderName == "folder"),
            It.IsAny<System.Threading.CancellationToken>()
        ), Times.Once);
    }

    [Fact]
    public async Task EnsureFolderPathRejectsMissingEntityBeforeAzureStorageCalls()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

        var reply = await service.EnsureFolderPath(
            new EnsureFolderPathRequest { FolderPath = { new FolderSegment { FolderName = "folder" } } },
            null
        );

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
        Assert.Equal("EntityName is required", reply.ErrorDetail);
        azureBlobStorage.VerifyNoOtherCalls();
        sharePoint.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadFileWithFolderPathEnsuresFolderAndUploadsBytes()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var storage = new Mock<IAzureBlobStorageService>();
        var bytes = Encoding.UTF8.GetBytes("payload");
        IReadOnlyList<BlobFolderSegment> capturedPath = null;
        Dictionary<string, string> capturedMetadata = null;
        var sequence = new MockSequence();
        storage.InSequence(sequence).Setup(manager => manager.EnsureFolderPathAsync(
                "account", It.IsAny<IReadOnlyList<BlobFolderSegment>>(), default))
            .Callback<string, IReadOnlyList<BlobFolderSegment>, System.Threading.CancellationToken>(
                (_, path, _) => capturedPath = path)
            .ReturnsAsync("/account/folder/child");
        storage.InSequence(sequence).Setup(manager => manager.GetServerRelativeUrl("account", ""))
            .Returns("/account");
        storage.InSequence(sequence).Setup(manager => manager.UploadFileAsync(
                "account", "folder/child", "file.txt", bytes, "text/plain",
                It.IsAny<Dictionary<string, string>>(), default))
            .Callback<string, string, string, byte[], string, Dictionary<string, string>, System.Threading.CancellationToken>(
                (_, _, _, _, _, metadata, _) => capturedMetadata = metadata)
            .ReturnsAsync("stored.txt");
        var service = CreateService(sharePoint, azureBlobStorage: storage);

        var reply = await service.UploadFileWithFolderPath(
            new UploadFileWithFolderPathRequest
            {
                EntityName = "account",
                FolderPath = {
                    new FolderSegment { FolderName = "folder", FolderNameSegment = "unused", FolderGuidSegment = "unused-guid" },
                    new FolderSegment { FolderNameSegment = "child", FolderGuidSegment = "686773fd-5655-f111-bec7-7ced8d0504da" }
                },
                FileName = "file.txt",
                ContentType = "text/plain",
                Data = ByteString.CopyFrom(bytes),
            },
            null
        );

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("stored.txt", reply.FileName);
        Assert.Equal("/account/folder/child", reply.ServerRelativeUrl);
        Assert.Equal(2, capturedPath.Count);
        Assert.Equal("folder", capturedPath[0].FolderName);
        Assert.Equal("unused", capturedPath[0].FolderNameSegment);
        Assert.Equal("unused-guid", capturedPath[0].FolderGuidSegment);
        Assert.Equal("child", capturedPath[1].FolderNameSegment);
        Assert.Equal("686773fd-5655-f111-bec7-7ced8d0504da", capturedPath[1].FolderGuidSegment);
        Assert.Equal(2, capturedMetadata.Count);
        Assert.Equal("account", capturedMetadata["entity_name"]);
        Assert.Equal("file.txt", capturedMetadata["original_file_name"]);
        storage.Verify(manager => manager.EnsureFolderPathAsync(
            "account", It.IsAny<IReadOnlyList<BlobFolderSegment>>(), default), Times.Once);
        storage.Verify(manager => manager.UploadFileAsync(
            "account", "folder/child", "file.txt", bytes, "text/plain",
            It.IsAny<Dictionary<string, string>>(), default), Times.Once);
        sharePoint.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("686773FD-5655-F111-BEC7-7CED8D0504DA", "686773fd-5655-f111-bec7-7ced8d0504da")]
    [InlineData("686773fd5655f111bec77ced8d0504da", "686773fd-5655-f111-bec7-7ced8d0504da")]
    [InlineData("Company_686773fd5655f111bec77ced8d0504da", null)]
    [InlineData("folder", null)]
    [InlineData("", null)]
    public async Task UploadFileWithFolderPathUsesOnlyStandaloneFirstFolderGuidForMetadata(string firstFolder, string expectedRecordId)
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var storage = new Mock<IAzureBlobStorageService>();
        Dictionary<string, string> capturedMetadata = null;
        storage.Setup(manager => manager.GetServerRelativeUrl("account", "")).Returns("/account");
        storage.Setup(manager => manager.EnsureFolderPathAsync(
                "account", It.IsAny<IReadOnlyList<BlobFolderSegment>>(), default))
            .ReturnsAsync("/account/folder");
        storage.Setup(manager => manager.UploadFileAsync(
                "account", "folder", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<string>(),
                It.IsAny<Dictionary<string, string>>(), default))
            .Callback<string, string, string, byte[], string, Dictionary<string, string>, System.Threading.CancellationToken>(
                (_, _, _, _, _, metadata, _) => capturedMetadata = metadata)
            .ReturnsAsync("short.txt");
        var service = CreateService(sharePoint, azureBlobStorage: storage);

        var reply = await service.UploadFileWithFolderPath(new UploadFileWithFolderPathRequest
        {
            EntityName = "account",
            FileName = "original-long-name.txt",
            ContentType = "text/plain",
            FolderPath = {
                new FolderSegment { FolderName = firstFolder, FolderNameSegment = "Company", FolderGuidSegment = "686773fd-5655-f111-bec7-7ced8d0504da" },
                new FolderSegment { FolderName = "686773fd-5655-f111-bec7-7ced8d0504da" }
            }
        }, null);

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal("short.txt", reply.FileName);
        Assert.Equal(expectedRecordId == null ? 2 : 3, capturedMetadata.Count);
        Assert.Equal("account", capturedMetadata["entity_name"]);
        Assert.Equal("original-long-name.txt", capturedMetadata["original_file_name"]);
        if (expectedRecordId == null)
            Assert.False(capturedMetadata.ContainsKey("record_id"));
        else
            Assert.Equal(expectedRecordId, capturedMetadata["record_id"]);
        sharePoint.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadFileWithFolderPathOmitsBlankMetadataAndReportsStorageFailure()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var storage = new Mock<IAzureBlobStorageService>();
        Dictionary<string, string> capturedMetadata = null;
        storage.Setup(manager => manager.GetServerRelativeUrl(" ", "")).Returns("/entity");
        storage.Setup(manager => manager.EnsureFolderPathAsync(
                " ", It.IsAny<IReadOnlyList<BlobFolderSegment>>(), default))
            .ReturnsAsync("/entity/folder");
        storage.Setup(manager => manager.UploadFileAsync(
                " ", "folder", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<string>(),
                It.IsAny<Dictionary<string, string>>(), default))
            .Callback<string, string, string, byte[], string, Dictionary<string, string>, System.Threading.CancellationToken>(
                (_, _, _, _, _, metadata, _) => capturedMetadata = metadata)
            .ThrowsAsync(new InvalidOperationException("storage failed"));
        var service = CreateService(sharePoint, azureBlobStorage: storage);

        var reply = await service.UploadFileWithFolderPath(new UploadFileWithFolderPathRequest
        {
            EntityName = " ", FileName = " ", ContentType = "text/plain",
            FolderPath = { new FolderSegment { FolderName = "folder" } }
        }, null);

        Assert.Equal(ResultStatus.Fail, reply.ResultStatus);
        Assert.Contains("ERROR in uploading file", reply.ErrorDetail);
        Assert.Empty(capturedMetadata);
        sharePoint.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadFileWithFolderPathForwardsAndPropagatesCancellation()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var storage = new Mock<IAzureBlobStorageService>();
        using var source = new System.Threading.CancellationTokenSource();
        var context = new Mock<Grpc.Core.ServerCallContext>();
        context.Protected().SetupGet<System.Threading.CancellationToken>("CancellationTokenCore").Returns(source.Token);
        storage.Setup(manager => manager.GetServerRelativeUrl("account", "")).Returns("/account");
        storage.Setup(manager => manager.EnsureFolderPathAsync(
                "account", It.IsAny<IReadOnlyList<BlobFolderSegment>>(), source.Token))
            .ReturnsAsync("/account/folder");
        storage.Setup(manager => manager.UploadFileAsync(
                "account", "folder", "file.txt", It.IsAny<byte[]>(),
                "text/plain", It.IsAny<Dictionary<string, string>>(), source.Token))
            .ThrowsAsync(new OperationCanceledException(source.Token));
        var service = CreateService(sharePoint, azureBlobStorage: storage);
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.UploadFileWithFolderPath(
            new UploadFileWithFolderPathRequest
            {
                EntityName = "account", FileName = "file.txt", ContentType = "text/plain",
                FolderPath = { new FolderSegment { FolderName = "folder" } }
            }, context.Object));

        storage.Verify(manager => manager.EnsureFolderPathAsync(
            "account", It.IsAny<IReadOnlyList<BlobFolderSegment>>(), source.Token), Times.Once);
        storage.Verify(manager => manager.UploadFileAsync(
            "account", "folder", "file.txt", It.IsAny<byte[]>(),
            "text/plain", It.IsAny<Dictionary<string, string>>(), source.Token), Times.Once);
        sharePoint.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(2, "/library/level1/level2")]
    [InlineData(3, "/library/level1/level2/level3")]
    public async Task EnsureFolderPathSupportsNestedExistingPaths(int segmentCount, string expectedPath)
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage.Setup(manager => manager.EnsureFolderPathAsync(
                "account",
                It.Is<IReadOnlyList<BlobFolderSegment>>(segments =>
                    segments.Count == segmentCount
                    && segments[0].FolderName == "level1"
                    && segments[1].FolderName == "level2"
                    && (segmentCount == 2 || segments[2].FolderName == "level3")),
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ReturnsAsync(expectedPath);
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);
        var request = new EnsureFolderPathRequest { EntityName = "account" };
        for (var index = 1; index <= segmentCount; index++)
        {
            request.FolderPath.Add(new FolderSegment { FolderName = $"level{index}" });
        }

        var reply = await service.EnsureFolderPath(request, null);

        Assert.Equal(ResultStatus.Success, reply.ResultStatus);
        Assert.Equal(expectedPath, reply.ServerRelativeUrl);
        azureBlobStorage.Verify(manager => manager.EnsureFolderPathAsync(
            "account",
            It.Is<IReadOnlyList<BlobFolderSegment>>(segments => segments.Count == segmentCount),
            It.IsAny<System.Threading.CancellationToken>()
        ), Times.Once);
    }

    [Fact]
    public async Task FileExistsConvertsAzureBlobFailureToErrorReply()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage
            .Setup(manager => manager.FileExistsInFolderAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<System.Threading.CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("failed"));
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

        var reply = await service.FileExists(new FileExistsRequest { EntityName = "account" }, null);

        Assert.Equal(FileExistStatus.Error, reply.ResultStatus);
        Assert.Contains("Error determining if file exists", reply.ErrorDetail);
        sharePoint.VerifyNoOtherCalls();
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
    public async Task UploadFileConvertsStorageFailureToFailureReply()
    {
        var sharePoint = new Mock<ISharePointFileManager>();
        var azureBlobStorage = new Mock<IAzureBlobStorageService>();
        azureBlobStorage
            .Setup(manager => manager.UploadFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<Dictionary<string, string>>(),
                It.IsAny<System.Threading.CancellationToken>()
            ))
            .ThrowsAsync(new InvalidOperationException("failed"));
        var service = CreateService(sharePoint, azureBlobStorage: azureBlobStorage);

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

    private static Gov.Lclb.Cllb.Services.FileManager.FileManagerService CreateService(
        Mock<ISharePointFileManager> sharePoint,
        bool disabled = false,
        Mock<IAzureBlobStorageService> azureBlobStorage = null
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
