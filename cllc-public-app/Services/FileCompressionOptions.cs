using PdfNetStack;

namespace Gov.Lclb.Cllb.Public.Services
{
    public class FileCompressionOptions
    {
        public bool FileCompressionEnabled { get; set; } = true;
        public int PdfMaxImageDpi { get; set; } = 150;
        public int PdfJpegQuality { get; set; } = 75;
        public CompressionEffort PdfCompressionEffort { get; set; } = CompressionEffort.Exhaustive;
    }
}