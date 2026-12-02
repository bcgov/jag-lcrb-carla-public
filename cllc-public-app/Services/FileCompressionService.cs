using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PdfNetStack;
using SkiaSharp;
using System;
using System.IO;
using System.Threading;

namespace Gov.Lclb.Cllb.Public.Services
{
    public class FileCompressionService : IFileCompressionService
    {
        private const long MaxDecodedImageBytes = 64L * 1024 * 1024;
        private readonly FileCompressionOptions _options;
        private readonly ILogger<FileCompressionService> _logger;

        public FileCompressionService(IOptions<FileCompressionOptions> options, ILogger<FileCompressionService> logger)
        {
            _options = options.Value;
            _logger = logger;
            _logger.LogDebug(
                "File compression options: FileCompressionEnabled={FileCompressionEnabled}, PdfMaxImageDpi={PdfMaxImageDpi}, PdfJpegQuality={PdfJpegQuality}, PdfCompressionEffort={PdfCompressionEffort}",
                _options.FileCompressionEnabled, _options.PdfMaxImageDpi, _options.PdfJpegQuality, _options.PdfCompressionEffort);
        }

        public bool FileCompressionEnabled() => _options.FileCompressionEnabled;

        public byte[] CompressImage(byte[] data, string contentType, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(data);
            cancellationToken.ThrowIfCancellationRequested();

            var format = contentType switch
            {
                "image/jpeg" => SKEncodedImageFormat.Jpeg,
                "image/png" => SKEncodedImageFormat.Png,
                _ => throw new ArgumentException("Only JPEG and PNG images are supported.", nameof(contentType))
            };

            using var input = new MemoryStream(data, writable: false);
            using var codec = SKCodec.Create(input);
            if (codec == null || codec.EncodedFormat != format)
            {
                _logger.LogWarning("Image compression could not decode the expected format; retaining original bytes.");
                return data;
            }

            // Re-encoding would discard orientation/animation metadata or reduce 16-bit PNG precision.
            if (codec.EncodedOrigin != SKEncodedOrigin.TopLeft || codec.FrameCount > 1 ||
                (format == SKEncodedImageFormat.Png && data.Length > 24 && data[24] > 8))
            {
                _logger.LogWarning("Image compression skipped to preserve orientation, animation or bit depth; retaining original bytes.");
                return data;
            }

            var info = codec.Info.WithAlphaType(SKAlphaType.Unpremul);
            if (info.Width <= 0 || info.Height <= 0 || info.BytesPerPixel <= 0 ||
                info.Width > MaxDecodedImageBytes / info.BytesPerPixel / info.Height)
            {
                _logger.LogWarning("Image compression skipped because dimensions {Width}x{Height} exceed the decoded image budget or are invalid; retaining original bytes.",
                    info.Width, info.Height);
                return data;
            }

            using var bitmap = new SKBitmap(info);
            var decodeResult = codec.GetPixels(info, bitmap.GetPixels());
            cancellationToken.ThrowIfCancellationRequested();
            if (decodeResult != SKCodecResult.Success)
            {
                _logger.LogWarning("Image compression decode returned {DecodeResult}; retaining original bytes.", decodeResult);
                return data;
            }

            using var pixels = bitmap.PeekPixels();
            using var encoded = format == SKEncodedImageFormat.Jpeg
                ? pixels.Encode(new SKJpegEncoderOptions(_options.PdfJpegQuality))
                : pixels.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.AllFilters, 9));
            cancellationToken.ThrowIfCancellationRequested();
            if (encoded == null || encoded.Size == 0)
            {
                _logger.LogWarning("Image compression could not encode the image; retaining original bytes.");
                return data;
            }

            return encoded.Size < data.Length ? encoded.ToArray() : data;
        }

        public byte[] CompressPdf(byte[] data, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(data);
            cancellationToken.ThrowIfCancellationRequested();

            var options = new PdfOptimizerOptions
            {
                MaxImageDpi = _options.PdfMaxImageDpi,
                JpegQuality = _options.PdfJpegQuality,
                Compression = _options.PdfCompressionEffort,
                Streaming = false
            };

            using var output = new MemoryStream();
            try
            {
                var result = PdfOptimizer.Optimize(data.AsMemory(), output, options, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                switch (result.Disposition)
                {
                    case OptimizationDisposition.Optimized:
                        return output.Length > 0 && output.Length < data.Length ? output.ToArray() : data;
                    case OptimizationDisposition.OriginalRetained:
                    case OptimizationDisposition.UnsupportedRetained:
                        // OriginalRetained can also mean verification failed, not just no size saving.
                        _logger.LogWarning("PDF compression retained original bytes ({Disposition}): {Reason}",
                            result.Disposition, result.Reason);
                        return data;
                    default:
                        throw new InvalidOperationException($"Unexpected PDF optimization disposition: {result.Disposition}.");
                }
            }
            catch (PdfFormatException exception)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _logger.LogWarning(exception, "PDF compression could not process the document; retaining original bytes.");
                return data;
            }
        }
    }
}