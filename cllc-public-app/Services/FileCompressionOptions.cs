using PdfNetStack;

namespace Gov.Lclb.Cllb.Public.Services
{
    public class FileCompressionOptions
    {
        public bool FileCompressionEnabled { get; set; } = true;
        public int MaxImageDpi { get; set; } = 150;
        public int JpegQuality { get; set; } = 75;
        public CompressionEffort Compression { get; set; } = CompressionEffort.Exhaustive;
    }
}