using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Gov.Lclb.Cllb.Interfaces;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Models;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services.Interfaces;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Gov.Lclb.Cllb.Services.FileManager;

/// <summary>
/// Methods and business logic for managing files in SharePoint.
/// </summary>
[Authorize]
public partial class FileManagerService : FileManager.FileManagerBase
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<FileManagerService> _logger;
    private readonly Func<ISharePointFileManager> _sharePointFileManagerFactory;
    private readonly IAzureBlobStorageService _fileStorageService;

    public FileManagerService(
        IConfiguration configuration,
        ILoggerFactory loggerFactory,
        Func<ISharePointFileManager> sharePointFileManagerFactory,
        IAzureBlobStorageService fileStorageService
    )
    {
        _configuration = configuration;
        _sharePointFileManagerFactory = sharePointFileManagerFactory;
        _fileStorageService = fileStorageService;
        _logger = loggerFactory.CreateLogger<FileManagerService>();
        _logger.LogDebug(
            "[FileManagerService] Constructor - ILoggerFactory is {LoggerFactoryStatus}",
            loggerFactory == null ? "NULL" : "available"
        );
    }

    public override Task<CreateFolderReply> CreateFolder(CreateFolderRequest request, ServerCallContext context)
    {
        _logger.LogDebug(
            "[FileManagerService] CreateFolder - START - EntityName: {EntityName}, FolderName: {FolderName}",
            request.EntityName,
            request.FolderName
        );
        var result = new CreateFolderReply();

        var logFolder = request.FolderName;

        var urlTitle = SharePointConstants.GetDocumentTemplateUrlPart(request.EntityName);
        _logger.LogDebug(
            "[FileManagerService] CreateFolder - ListTitle: {ListTitle}, UrlTitle: {UrlTitle}",
            request.FolderName,
            urlTitle
        );

        _logger.LogDebug("[FileManagerService] CreateFolder - Checking if folder exists");
        var folderExists = false;
        try
        {
            var folderExistsResult1 = _fileStorageService
                .FolderExistsAsync(urlTitle, request.FolderName)
                .GetAwaiter()
                .GetResult();
            if (folderExistsResult1)
            {
                _logger.LogDebug("[FileManagerService] CreateFolder - Folder already exists");
                folderExists = true;
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, "[FileManagerService] CreateFolder - Generic Exception creating azure blob storage folder");
            folderExists = false;
        }

        if (folderExists)
        {
            _logger.LogDebug("[FileManagerService] CreateFolder - Folder exists, returning success");
            result.ResultStatus = ResultStatus.Success;
        }
        else
        {
            _logger.LogDebug("[FileManagerService] CreateFolder - Folder does not exist, attempting to create");
            try
            {
                _fileStorageService.CreateFolderAsync(urlTitle, request.FolderName).GetAwaiter().GetResult();
                var folderExistsResult2 = _fileStorageService
                    .FolderExistsAsync(urlTitle, request.FolderName)
                    .GetAwaiter()
                    .GetResult();
                if (folderExistsResult2)
                {
                    result.ResultStatus = ResultStatus.Success;
                    _logger.LogInformation(
                        "[FileManagerService] CreateFolder - successfully created folder {FolderName} in {ListTitle}",
                        logFolder,
                        request.FolderName
                    );
                }
            }
            catch (Exception e)
            {
                result.ResultStatus = ResultStatus.Fail;
                result.ErrorDetail = $"[FileManagerService] CreateFolder - ERROR in creating folder {logFolder}";
                _logger.LogError(e, "{ErrorDetail}", result.ErrorDetail);
            }
        }

        _logger.LogDebug("[FileManagerService] CreateFolder - END - ResultStatus: {ResultStatus}", result.ResultStatus);
        return Task.FromResult(result);
    }

    public override async Task<FileExistsReply> FileExists(FileExistsRequest request, ServerCallContext context)
    {
        var cancellationToken = context?.CancellationToken ?? default;
        _logger.LogDebug(
            "[FileManagerService] FileExists - START - EntityName: {EntityName}, FolderName: {FolderName}, ServerRelativeUrl: {ServerRelativeUrl}",
            request.EntityName,
            request.FolderName,
            request.ServerRelativeUrl
        );
        var result = new FileExistsReply();

        _logger.LogDebug("[FileManagerService] FileExists - Checking Azure Blob Storage");
        try
        {
            var exists = await _fileStorageService.FileExistsInFolderAsync(
                SharePointConstants.GetDocumentTemplateUrlPart(request.EntityName),
                request.FolderName,
                request.DocumentType,
                request.ServerRelativeUrl,
                cancellationToken
            );

            result.ResultStatus = exists ? FileExistStatus.Exist : FileExistStatus.NotExist;
            _logger.LogDebug(
                "[FileManagerService] FileExists - file {Outcome} at {ServerRelativeUrl}",
                exists ? "exists" : "does not exist",
                request.ServerRelativeUrl
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            result.ResultStatus = FileExistStatus.Error;
            result.ErrorDetail = "[FileManagerService] FileExists - Error determining if file exists";
            _logger.LogError(e, "{ErrorDetail}", result.ErrorDetail);
        }

        _logger.LogDebug("[FileManagerService] FileExists - END - ResultStatus: {ResultStatus}", result.ResultStatus);
        return result;
    }

    public override async Task<EnsureFolderPathReply> EnsureFolderPath(
    EnsureFolderPathRequest request,
    ServerCallContext context
)
    {
        _logger.LogDebug(
            "EnsureFolderPath - START - EntityName: {EntityName}, FolderPath segments: {Count}",
            request.EntityName,
            request.FolderPath?.Count ?? 0
        );

        // Validate request before processing folder segments
        var validationResult = ValidateFolderPath(request);
        if (validationResult.ResultStatus == ResultStatus.Fail)
        {
            _logger.LogWarning("ValidateFolderPath - FAILED: {ErrorDetail}", validationResult.ErrorDetail);
            return validationResult;
        }

        var result = new EnsureFolderPathReply();
        var folderPath = request.FolderPath
                            .Select(segment => new BlobFolderSegment
                            {
                                FolderName = segment.FolderName,
                                FolderNameSegment = segment.FolderNameSegment,
                                FolderGuidSegment = segment.FolderGuidSegment,
                            })
                            .ToArray();

        result.ServerRelativeUrl = await _fileStorageService.EnsureFolderPathAsync(request.EntityName, folderPath);
        result.ResultStatus = ResultStatus.Success;

        _logger.LogDebug(
            "EnsureFolderPath - END - ResultStatus: {ResultStatus}, ServerRelativeUrl: {ServerRelativeUrl}",
            result.ResultStatus,
            result.ServerRelativeUrl
        );

        return result;

        EnsureFolderPathReply ValidateFolderPath(EnsureFolderPathRequest request)
        {
            _logger.LogDebug("ValidateFolderPath - START");
            var result = new EnsureFolderPathReply();

            // Basic validation - ensure EntityName is provided
            if (string.IsNullOrEmpty(request.EntityName?.Trim()))
            {
                _logger.LogWarning("EnsureFolderPath: Invalid request - EntityName is required");
                result.ResultStatus = ResultStatus.Fail;
                result.ErrorDetail = "EntityName is required";
                return result;
            }

            // Validate folder path segments if provided
            if (request.FolderPath == null || request.FolderPath.Count == 0)
            {
                _logger.LogWarning("EnsureFolderPath: Invalid request - At least 1 FolderPath item is required");
                result.ResultStatus = ResultStatus.Fail;
                result.ErrorDetail = "At least 1 FolderPath item is required";
                return result;
            }

            if (request.FolderPath.Count > 3)
            {
                _logger.LogWarning("EnsureFolderPath: Invalid request - At most 3 FolderPath items are allowed");
                result.ResultStatus = ResultStatus.Fail;
                result.ErrorDetail = "At most 3 FolderPath items are allowed";
                return result;
            }

            for (int i = 0; i < request.FolderPath.Count; i++)
            {
                var segment = request.FolderPath[i];
                _logger.LogDebug("_validateEnsureFolderPathRequest - Validating segment {Index}", i + 1);
                var segmentValidationResult = ValidateFolderSegment(segment, i);
                if (segmentValidationResult.ResultStatus == ResultStatus.Fail)
                {
                    _logger.LogWarning(
                        "_validateEnsureFolderPathRequest - Segment {Index} validation failed: {ErrorDetail}",
                        i + 1,
                        segmentValidationResult.ErrorDetail
                    );
                    return segmentValidationResult;
                }
            }

            _logger.LogDebug("_validateEnsureFolderPathRequest - All validations passed");
            result.ResultStatus = ResultStatus.Success;

            return result;
        }
    }

    public override Task<DeleteFileReply> DeleteFile(DeleteFileRequest request, ServerCallContext context)
    {
        _logger.LogDebug(
            "[FileManagerService] DeleteFile - START - ServerRelativeUrl: {ServerRelativeUrl}",
            request.ServerRelativeUrl
        );
        var result = new DeleteFileReply();

        var logUrl = request.ServerRelativeUrl;


        _logger.LogDebug("[FileManagerService] DeleteFile - Calling SharePoint delete");
        try
        {
            var success = _fileStorageService.DeleteFileAsync(request.ServerRelativeUrl).GetAwaiter().GetResult();

            if (success)
            {
                result.ResultStatus = ResultStatus.Success;
                _logger.LogInformation("[FileManagerService] DeleteFile - successfully deleted file at {Url}", logUrl);
            }
            else
            {
                result.ResultStatus = ResultStatus.Fail;
            }
        }
        catch (Exception e)
        {
            result.ResultStatus = ResultStatus.Fail;
            result.ErrorDetail = $"[FileManagerService] DeleteFile - ERROR in deleting file {logUrl}";
            _logger.LogError(e, "{ErrorDetail}", result.ErrorDetail);
        }

        _logger.LogDebug("[FileManagerService] DeleteFile - END - ResultStatus: {ResultStatus}", result.ResultStatus);
        return Task.FromResult(result);
    }

    public override Task<DownloadFileReply> DownloadFile(DownloadFileRequest request, ServerCallContext context)
    {
        _logger.LogDebug(
            "[FileManagerService] DownloadFile - START - ServerRelativeUrl: {ServerRelativeUrl}",
            request.ServerRelativeUrl
        );
        var result = new DownloadFileReply();

        var logUrl = request.ServerRelativeUrl;

        _logger.LogDebug("[FileManagerService] DownloadFile - Calling storage service download");
        try
        {
            var data = _fileStorageService.DownloadFileAsync(request.ServerRelativeUrl).GetAwaiter().GetResult();

            if (data != null)
            {
                result.ResultStatus = ResultStatus.Success;
                result.Data = ByteString.CopyFrom(data);
                _logger.LogInformation(
                    "[FileManagerService] DownloadFile - successfully downloaded file from {Url}, size: {Size} bytes",
                    logUrl,
                    data.Length
                );
            }
            else
            {
                result.ResultStatus = ResultStatus.Fail;
            }
        }
        catch (Exception e)
        {
            result.ResultStatus = ResultStatus.Fail;
            result.ErrorDetail = $"[FileManagerService] DownloadFile - ERROR in downloading file {logUrl}";
            _logger.LogError(e, "{ErrorDetail}", result.ErrorDetail);
        }

        _logger.LogDebug("[FileManagerService] DownloadFile - END - ResultStatus: {ResultStatus}", result.ResultStatus);
        return Task.FromResult(result);
    }

    public override async Task<UploadFileReply> UploadFile(UploadFileRequest request, ServerCallContext context)
    {
        _logger.LogDebug(
            "[FileManagerService] UploadFile - START - EntityName: {EntityName}, FolderName: {FolderName}, FileName: {FileName}",
            request.EntityName,
            request.FolderName,
            request.FileName
        );

        var result = new UploadFileReply();

        try
        {
            _logger.LogDebug("[FileManagerService] UploadFile - Calling Azure Blob Storage upload");

            var fileName = await _fileStorageService.UploadFileAsync(
                request.EntityName,
                request.FolderName,
                request.FileName,
                request.Data.ToByteArray(),
                request.ContentType,
                GenerateBlobMetadata(request),
                context?.CancellationToken ?? default
            );

            result.FileName = fileName;
            result.ResultStatus = ResultStatus.Success;

            _logger.LogInformation(
                "[FileManagerService] UploadFile - successfully uploaded file {FileName} to entity {EntityName}, folder {FolderName}",
                fileName,
                request.EntityName,
                request.FolderName
            );
        }
        catch (Exception e)
        {
            result.ResultStatus = ResultStatus.Fail;
            result.ErrorDetail =
                $"[FileManagerService] UploadFile - ERROR in uploading file {request.FileName} to folder {request.FolderName}";
            _logger.LogError(e, "{ErrorDetail}", result.ErrorDetail);
        }

        _logger.LogDebug("[FileManagerService] UploadFile - END - ResultStatus: {ResultStatus}", result.ResultStatus);

        return result;
    }

    public override async Task<UploadFileReply> UploadFileWithFolderPath(UploadFileWithFolderPathRequest request, ServerCallContext context)
    {
        _logger.LogDebug(
            "UploadFileWithFolderPath - START - EntityName: {EntityName}, FileName: {FileName}, FolderPath segments: {Count}",
            request.EntityName,
            request.FileName,
            request.FolderPath?.Count ?? 0
        );
        var response = new UploadFileReply();
        var cancellationToken = context?.CancellationToken ?? default;
        try
        {
            var folderPath = request.FolderPath.Select(segment => new BlobFolderSegment
            {
                FolderName = segment.FolderName,
                FolderNameSegment = segment.FolderNameSegment,
                FolderGuidSegment = segment.FolderGuidSegment,
            }).ToArray();

            var metadata = GenerateBlobMetadata(request.EntityName, request.FileName, request.FolderPath.FirstOrDefault()?.FolderName);
            var serverRelativeUrl = await _fileStorageService.EnsureFolderPathAsync(
                request.EntityName,
                folderPath,
                cancellationToken
            );
            var entityRootUrl = _fileStorageService.GetServerRelativeUrl(request.EntityName, string.Empty).TrimEnd('/');
            var entityRootPrefix = entityRootUrl + "/";
            if (!serverRelativeUrl.StartsWith(entityRootPrefix, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Resolved folder path is not under the requested entity root.");
            }

            var folderName = serverRelativeUrl[entityRootPrefix.Length..];
            var fileName = await _fileStorageService.UploadFileAsync(
                request.EntityName,
                folderName,
                request.FileName,
                request.Data.ToByteArray(),
                request.ContentType,
                metadata,
                cancellationToken
            );

            response.FileName = fileName;
            response.ServerRelativeUrl = serverRelativeUrl;
            response.ResultStatus = ResultStatus.Success;

            _logger.LogInformation(
                "UploadFileWithFolderPath - END - Successfully uploaded file {FileName} to {ServerRelativeUrl}",
                fileName,
                serverRelativeUrl
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            response.ResultStatus = ResultStatus.Fail;
            response.ErrorDetail = $"UploadFileWithFolderPath - ERROR in uploading file {request.FileName} for entity {request.EntityName}";
            _logger.LogError(ex, "{ErrorDetail}", response.ErrorDetail);
        }

        return response;
    }

    public override async Task<FolderFilesReply> FolderFiles(FolderFilesRequest request, ServerCallContext context)
    {
        _logger.LogDebug(
            "[FileManagerService] FolderFiles - START - EntityName: {EntityName}, FolderName: {FolderName}, DocumentType: {DocumentType}",
            request.EntityName,
            request.FolderName,
            request.DocumentType
        );
        var result = new FolderFilesReply();

        try
        {
            _logger.LogDebug("[FileManagerService] FolderFiles - Getting file details list from Azure Blob Storage");
            var fileDetailsList = await _fileStorageService.GetFileDetailsListInFolderAsync(request.EntityName, request.FolderName, request.DocumentType);
            _logger.LogDebug("[FileManagerService] FolderFiles - GetFileDetailsListInFolderAsync returned {Count} items", fileDetailsList.Count);

            foreach (var item in fileDetailsList)
            {
                var newItem = new FileSystemItem
                {
                    DocumentType = item.DocumentType,
                    Name = item.Name,
                    ServerRelativeUrl = item.ServerRelativeUrl,
                    Size = item.Size,
                };
                if (item.TimeCreated.HasValue)
                {
                    newItem.TimeCreated = Timestamp.FromDateTimeOffset(item.TimeCreated.Value);
                }
                if (item.TimeLastModified.HasValue)
                {
                    newItem.TimeLastModified = Timestamp.FromDateTimeOffset(item.TimeLastModified.Value);
                }

                result.Files.Add(newItem);
            }

            result.ResultStatus = ResultStatus.Success;
            _logger.LogInformation(
                "[FileManagerService] FolderFiles - successfully retrieved {Count} files from folder {FolderName} in entity {EntityName}",
                result.Files.Count,
                request.FolderName,
                request.EntityName
            );
        }
        catch (Exception ex)
        {
            result.ResultStatus = ResultStatus.Fail;
            result.ErrorDetail = "[FileManagerService] FolderFiles - Error getting Azure Blob Storage file list";
            _logger.LogError(ex, "{ErrorDetail}", result.ErrorDetail);
        }

        _logger.LogDebug("[FileManagerService] FolderFiles - END - ResultStatus: {ResultStatus}", result.ResultStatus);
        return result;
    }

    [AllowAnonymous]
    public override Task<TokenReply> GetToken(TokenRequest request, ServerCallContext context)
    {
        _logger.LogDebug("[FileManagerService] GetToken - START");
        var result = new TokenReply();
        result.ResultStatus = ResultStatus.Fail;

        var configuredSecret = _configuration["JWT_TOKEN_KEY"];
        if (configuredSecret.Equals(request.Secret))
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuredSecret));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var jwtSecurityToken = new JwtSecurityToken(
                _configuration["JWT_VALID_ISSUER"],
                _configuration["JWT_VALID_AUDIENCE"],
                expires: DateTime.UtcNow.AddYears(5),
                signingCredentials: creds
            );
            result.Token = new JwtSecurityTokenHandler().WriteToken(jwtSecurityToken);
            result.ResultStatus = ResultStatus.Success;
            _logger.LogInformation("[FileManagerService] GetToken - successfully generated authentication token");
        }
        else
        {
            _logger.LogWarning("[FileManagerService] GetToken - Invalid secret provided");
            result.ErrorDetail = "[FileManagerService] GetToken - Invalid Secret";
        }

        _logger.LogDebug("[FileManagerService] GetToken - END - ResultStatus: {ResultStatus}", result.ResultStatus);
        return Task.FromResult(result);
    }

    public override Task<TruncatedFilenameReply> GetTruncatedFilename(TruncatedFilenameRequest request, ServerCallContext context)
    {
        _logger.LogDebug(
            "[FileManagerService] GetTruncatedFilename - START - EntityName: {EntityName}, FileName: {FileName}, FolderName: {FolderName}",
            request.EntityName,
            request.FileName,
            request.FolderName
        );
        var result = new TruncatedFilenameReply();

        if (_configuration["DISABLE_SHAREPOINT_INTEGRATION"] == "true")
        {
            _logger.LogDebug("[FileManagerService] GetTruncatedFilename - SharePoint integration disabled");
            result.ResultStatus = ResultStatus.Success;
            result.FileName = request.FileName;
            return Task.FromResult(result);
        }

        var logFileName = request.FileName;
        var logFolderName = request.FolderName;

        try
        {
            var _sharePointFileManager = _sharePointFileManagerFactory();

            // Ask SharePoint whether this filename would be truncated upon upload
            var urlTitle = SharePointConstants.GetDocumentTemplateUrlPart(request.EntityName);
            var maybeTruncated = _sharePointFileManager.GetTruncatedFileName(
                request.FileName,
                urlTitle,
                request.FolderName
            );
            result.FileName = maybeTruncated;
            result.ResultStatus = ResultStatus.Success;
            _logger.LogInformation(
                "[FileManagerService] GetTruncatedFilename - successfully computed filename {TruncatedFileName} for {FileName}",
                maybeTruncated,
                logFileName
            );
        }
        catch (SharePointRestException ex)
        {
            result.ResultStatus = ResultStatus.Fail;
            result.ErrorDetail =
                $"[FileManagerService] GetTruncatedFilename - ERROR in getting truncated filename {logFileName} for folder {logFolderName}";
            _logger.LogError(
                ex,
                "{ErrorDetail} - Status: {StatusCode}, Request: {RequestUri}, Response: {Response}",
                result.ErrorDetail,
                ex.Response?.StatusCode,
                ex.Request?.RequestUri,
                ex.Response?.Content
            );
        }

        _logger.LogDebug(
            "[FileManagerService] GetTruncatedFilename - END - ResultStatus: {ResultStatus}",
            result.ResultStatus
        );
        return Task.FromResult(result);
    }

    private static Dictionary<string, string> GenerateBlobMetadata(UploadFileRequest request)
        => GenerateBlobMetadata(request.EntityName, request.FileName, request.FolderName);

    private static Dictionary<string, string> GenerateBlobMetadata(string entityName, string fileName, string folderName)
    {
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        AddMetadata("entity_name", entityName);
        AddMetadata("original_file_name", fileName);

        if (!string.IsNullOrWhiteSpace(folderName))
        {
            var relativePath = folderName.StartsWith('/') ? folderName[1..] : folderName;
            var firstSegment = relativePath.Split('/', 2)[0];
            if (Guid.TryParse(firstSegment, out var recordId))
            {
                AddMetadata("record_id", recordId.ToString("D"));
            }
        }

        return metadata;

        void AddMetadata(string key, string value)
        {
            if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(value))
            {
                metadata.Add(key, value);
            }
        }
    }

    private EnsureFolderPathReply ValidateFolderSegment(FolderSegment segment, int segmentIndex)
    {
        _logger.LogDebug("_validateFolderSegment - Validating segment {Index}", segmentIndex + 1);
        var result = new EnsureFolderPathReply();

        var folderName = segment.FolderName?.Trim();
        var folderNameSegment = segment.FolderNameSegment?.Trim();
        var folderGuidSegment = segment.FolderGuidSegment?.Trim();
        _logger.LogDebug(
            "_validateFolderSegment - FolderName: {FolderName}, FolderNameSegment: {FolderNameSegment}, FolderGuidSegment: {FolderGuidSegment}",
            folderName,
            folderNameSegment,
            folderGuidSegment
        );

        if (
            string.IsNullOrEmpty(folderName)
            && string.IsNullOrEmpty(folderNameSegment)
            && string.IsNullOrEmpty(folderGuidSegment)
        )
        {
            _logger.LogWarning(
                "_validateFolderSegment - Segment {Index} has no valid folder identifier",
                segmentIndex + 1
            );
            result.ResultStatus = ResultStatus.Fail;
            result.ErrorDetail =
                $"Invalid folder path: Segment {segmentIndex + 1} must have at least one of FolderName or FolderGuidSegment";
            return result;
        }

        if (string.IsNullOrEmpty(folderName))
        {
            if (string.IsNullOrEmpty(folderGuidSegment))
            {
                _logger.LogWarning(
                    "EnsureFolderPath: Invalid request - Segment {Index} has no FolderName and also no FolderGuidSegment. FolderNameSegment: {FolderNameSegment}, FolderGuidSegment: {FolderGuidSegment}",
                    segmentIndex,
                    folderNameSegment ?? "null",
                    folderGuidSegment ?? "null"
                );
                result.ResultStatus = ResultStatus.Fail;
                result.ErrorDetail =
                    $"Invalid folder path: Segment {segmentIndex + 1} must have either FolderName or both FolderNameSegment and FolderGuidSegment";
                return result;
            }
        }

        _logger.LogDebug("_validateFolderSegment - Segment {Index} validation passed", segmentIndex + 1);
        result.ResultStatus = ResultStatus.Success;
        return result;
    }

}
