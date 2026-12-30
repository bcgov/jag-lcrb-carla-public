using System.Collections.Generic;

namespace Gov.Lclb.Cllb.Services.FileManager.Models;

public class UploadFileWithFolderPathDto
{
    public string EntityName { get; set; }
    public List<FolderSegmentDto> FolderPath { get; set; }
    public string FileName { get; set; }
    public string ContentType { get; set; }
    public string Data { get; set; } // base64 string
}