using System;
using System.Collections.Generic;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Gov.Lclb.Cllb.Interfaces;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Models;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Utilities;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Org.BouncyCastle.Asn1.Ocsp;
using Serilog;

namespace Gov.Lclb.Cllb.Services.FileManager;

/// <summary>
/// New methods added for enhanced folder searching and creation capabilities. These were added to support the
/// temporary period when Cloud Dynamics had to interface with On-Prem SharePoint, by routing through the File
/// Manager Service.
/// </summary>
[Authorize]
public partial class FileManagerService : FileManager.FileManagerBase
{
    const int MAX_TOTAL_LENGTH = 160; // Tested against OnPrem SharePoint to determine max path length that can be reliably used
    const int MAX_SEGMENT_LENGTH = 128;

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
        var result = await _ensureFolderPath(request);

        return result;
    }

    public override async Task<UploadFileReply> UploadFileWithFolderPath(
        UploadFileWithFolderPathRequest request,
        ServerCallContext context
    )
    {
        _logger.LogDebug(
            "UploadFileWithFolderPath - START - EntityName: {EntityName}, FileName: {FileName}, FolderPath segments: {Count}",
            request.EntityName,
            request.FileName,
            request.FolderPath?.Count ?? 0
        );
        var ensureFolderPathRequest = new EnsureFolderPathRequest
        {
            EntityName = request.EntityName,
            FolderPath = { request.FolderPath },
        };

        _logger.LogDebug("UploadFileWithFolderPath - Ensuring folder path exists");
        var result = await _ensureFolderPath(ensureFolderPathRequest);

        _logger.LogDebug(
            "UploadFileWithFolderPath - Folder path ensured at: {ServerRelativeUrl}",
            result.ServerRelativeUrl
        );
        var _sharePointFileManager = _sharePointFileManagerFactory();

        _logger.LogDebug(
            "UploadFileWithFolderPath - Uploading file {FileName} to {ServerRelativeUrl}",
            request.FileName,
            result.ServerRelativeUrl
        );
        var fileName = _sharePointFileManager
            .UploadFile2(result.ServerRelativeUrl, request.FileName, request.Data.ToByteArray(), request.ContentType)
            .GetAwaiter()
            .GetResult();

        var response = new UploadFileReply();

        response.FileName = fileName;
        response.ServerRelativeUrl = result.ServerRelativeUrl;
        response.ResultStatus = ResultStatus.Success;

        _logger.LogInformation(
            "UploadFileWithFolderPath - END - Successfully uploaded file {FileName} to {ServerRelativeUrl}",
            fileName,
            result.ServerRelativeUrl
        );
        return response;
    }

    public async Task<EnsureFolderPathReply> _ensureFolderPath(EnsureFolderPathRequest request)
    {
        _logger.LogDebug(
            "_ensureFolderPath - START - EntityName: {EntityName}, FolderPath segments: {Count}",
            request.EntityName,
            request.FolderPath?.Count ?? 0
        );
        var result = new EnsureFolderPathReply();

        _logger.LogDebug(
            "EnsureFolderPath: Building folder path with {Count} segments",
            request.FolderPath?.Count ?? 0
        );

        // Validate request before processing folder segments
        _logger.LogDebug("_ensureFolderPath - Validating request");
        var validationResult = _validateEnsureFolderPathRequest(request);
        if (validationResult.ResultStatus == ResultStatus.Fail)
        {
            _logger.LogWarning("_ensureFolderPath - Validation FAILED: {ErrorDetail}", validationResult.ErrorDetail);
            return validationResult;
        }
        _logger.LogDebug("_ensureFolderPath - Validation passed");


        var folderPath = request.FolderPath.Select(segment => new BlobFolderSegment
        {
            FolderNameSegment = segment.FolderNameSegment,
            FolderGuidSegment = segment.FolderGuidSegment,
            FolderName = segment.FolderName
        }).ToArray();

        _logger.LogDebug("_ensureFolderPath - creating folder path");
        var serverRelativeUrl = await _fileStorageService.EnsureFolderPathAsync(request.EntityName, folderPath);
        _logger.LogDebug("_ensureFolderPath - created folder path");

        result.ResultStatus = ResultStatus.Success;
        result.ServerRelativeUrl = serverRelativeUrl;
        return result;
    }

    public EnsureFolderPathReply _validateEnsureFolderPathRequest(EnsureFolderPathRequest request)
    {
        _logger.LogDebug("_validateEnsureFolderPathRequest - START");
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
            var segmentValidationResult = _validateFolderSegment(segment, i);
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

    public EnsureFolderPathReply _validateFolderSegment(FolderSegment segment, int segmentIndex)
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

    public string _truncateFolderName(string name, int maxSegmentLength = MAX_SEGMENT_LENGTH)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        if (name.Length <= maxSegmentLength)
        {
            return name;
        }

        _logger.LogWarning(
            "Truncating folder name to max length of {MaxLength} characters to comply with SharePoint limits",
            maxSegmentLength
        );
        return name.Substring(0, maxSegmentLength);
    }

    public string _sanitizeGuid(string guid)
    {
        return guid.Trim().Replace("-", "").ToUpper();
    }

    public string _buildFolderNameFromSegment(
        string folderNameSegment,
        string folderGuidSegment,
        int maxSegmentLength = MAX_SEGMENT_LENGTH
    )
    {
        var sanitizedFolderGuidSegment = folderGuidSegment;
        if (!string.IsNullOrEmpty(folderGuidSegment))
        {
            sanitizedFolderGuidSegment = _sanitizeGuid(folderGuidSegment);
        }

        var maxFolderNameSegmentLength = maxSegmentLength - (sanitizedFolderGuidSegment.Length + 1); // +1 for the underscore separator

        var truncatedFolderNameSegment = _truncateFolderName(folderNameSegment, maxFolderNameSegmentLength);

        return $"{truncatedFolderNameSegment}_{sanitizedFolderGuidSegment}";
    }

   
    public async Task<BlobFolderItem> CreateFolder(string entityName, string parentRelativePath, string folderName)
    {
        _logger.LogDebug(
            "CreateFolder - Creating folder {FolderName} at {ParentRelativePath}",
            folderName,
            parentRelativePath
        );
        var sanitizedFolderName = BlobPathSanitizer.FixSegment(folderName, entityName);
        var relativeUrl = $"{parentRelativePath.TrimEnd('/')}/{Uri.EscapeDataString(sanitizedFolderName)}";
        var result = await _fileStorageService.CreateFolderByRelativeUrlAsync(relativeUrl);
        _logger.LogDebug("CreateFolder - Folder created successfully: {ServerRelativeUrl}", result.ServerRelativeUrl);
        return result;
    }

    public Task<BlobFolderItem> CreateFolder(
        string entityName,
        string parentRelativePath,
        string folderNameSegment,
        string folderGuidSegment
    )
    {
        var folderName = BlobPathSanitizer.BuildFolderNameFromSegment(folderNameSegment, folderGuidSegment, entityName: entityName);
        return CreateFolder(entityName, parentRelativePath, folderName);
    }
}
