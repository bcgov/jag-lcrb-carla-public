using System.Collections.Generic;

namespace Gov.Lclb.Cllb.Services.FileManager.Models;

public class EnsureFolderPathDto
{
    public string EntityName { get; set; }
    public List<FolderSegmentDto> FolderPath { get; set; }
}
