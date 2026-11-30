using System.Threading;

namespace Gov.Lclb.Cllb.Public.Services
{
    public interface IFileCompressionService
    {
        bool FileCompressionEnabled();
        byte[] CompressImage(byte[] data, string contentType, CancellationToken cancellationToken = default);
        byte[] CompressPdf(byte[] data, CancellationToken cancellationToken = default);
    }
}