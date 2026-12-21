using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Gov.Lclb.Cllb.Interfaces;

/// <summary>
/// This class is only for backwards compatibility with existing legacy code so that the ISharePointFileManager
/// interface can be used without modification.
/// </summary>
public partial class CloudSharePointFileManager : ISharePointFileManager
{
    public Task<List<FolderItem>> GetFoldersInDocumentLibraryAfterDate(
        string listTitle,
        DateTime afterDate
    )
    {
        return Task.FromException<List<FolderItem>>(new NotImplementedException());
    }

    public Task<List<FolderItem>> FindFolderOne(string entityName, string folderGuidSegment)
    {
        return Task.FromException<List<FolderItem>>(new NotImplementedException());
    }

    public Task<List<FolderItem>> FindFolderTwo(
        string parentRelativePath,
        string rawFolderName
    )
    {
        return Task.FromException<List<FolderItem>>(new NotImplementedException());
    }

    public Task<List<FolderItem>> FindFolderThree(
        string parentRelativePath,
        string rawFolderNameSegment,
        string rawFolderGuidSegment
    )
    {
        return Task.FromException<List<FolderItem>>(new NotImplementedException());
    }

    public Task<FolderItem> CreateFolder2(string relativeUrl)
    {
        return Task.FromException<FolderItem>(new NotImplementedException());
    }

    public Task<string> UploadFile2(
        string serverRelativeUrl,
        string fileName,
        byte[] fileData,
        string contentType
    )
    {
        return Task.FromException<string>(new NotImplementedException());
    }
}
