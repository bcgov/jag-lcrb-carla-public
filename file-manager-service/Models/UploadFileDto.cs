namespace Gov.Lclb.Cllb.Services.FileManager.Models;

public class UploadFileDto
{
    public string EntityName { get; set; }
    public string FolderName { get; set; }
    public string FileName { get; set; }
    public string ContentType { get; set; }
    public string Data { get; set; } // base64 string
}
