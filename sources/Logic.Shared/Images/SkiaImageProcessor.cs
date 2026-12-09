using Shared.Enums;
using Shared.Interfaces.Services;
using Shared.Models.Internal.Files;
using Shared.Models.Internal.Profile;
using SkiaSharp;

namespace Logic.Shared.Images
{
    /// <summary>Bildverarbeitung mit SkiaSharp (MIT-Lizenz).</summary>
    public class SkiaImageProcessor : IImageProcessor
    {
        public const int ProfilePictureSize = 512;

        private const int WebpQuality = 85;

        /// <summary>Schutz vor "Decompression Bombs": max. 40 Megapixel.</summary>
        private const long MaxPixels = 40_000_000;

        /// <summary>
        /// Nur diese Formate werden dekodiert. Der Codec liest vorher nur den Header;
        /// andere Formate (GIF, BMP, ICO, HEIF, ...) werden abgelehnt, bevor Pixeldaten geparst werden.
        /// </summary>
        private static readonly HashSet<SKEncodedImageFormat> AllowedFormats =
            [SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp];

        private const string InvalidImageMessage = "Die Datei ist kein gültiges Bild (erlaubt: JPEG, PNG, WebP).";

        public async Task<ProcessedImage> ProcessProfilePictureAsync(Stream input, CancellationToken ct = default)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            {
                await input.CopyToAsync(buffer, ct);
                bytes = buffer.ToArray();
            }

            ct.ThrowIfCancellationRequested();

            using var data = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(data)
                ?? throw new ProfileException(ProfileErrorTypeEnum.InvalidImage, InvalidImageMessage);

            if (!AllowedFormats.Contains(codec.EncodedFormat))
            {
                throw new ProfileException(ProfileErrorTypeEnum.InvalidImage, InvalidImageMessage);
            }

            var width = codec.Info.Width;
            var height = codec.Info.Height;

            if (width <= 0 || height <= 0)
            {
                throw new ProfileException(ProfileErrorTypeEnum.InvalidImage, InvalidImageMessage);
            }

            if ((long)width * height > MaxPixels)
            {
                throw new ProfileException(ProfileErrorTypeEnum.ImageTooLarge, "Das Bild hat zu viele Pixel (max. 40 Megapixel).");
            }

            var decodeInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var decoded = new SKBitmap(decodeInfo);
            var result = codec.GetPixels(decodeInfo, decoded.GetPixels());
            if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            {
                throw new ProfileException(ProfileErrorTypeEnum.InvalidImage, InvalidImageMessage);
            }

            using var oriented = ApplyOrientation(decoded, codec.EncodedOrigin);
            using var squared = CropToSquare(oriented, ProfilePictureSize);

            // Skia schreibt beim Kodieren keine Metadaten: EXIF (inkl. GPS), XMP usw. fallen weg.
            using var encoded = squared.Encode(SKEncodedImageFormat.Webp, WebpQuality)
                ?? throw new InvalidOperationException("WebP-Kodierung fehlgeschlagen.");

            return new ProcessedImage(encoded.ToArray(), "image/webp", ".webp");
        }

        /// <summary>Mittiger quadratischer Ausschnitt, skaliert auf size×size.</summary>
        private static SKImage CropToSquare(SKBitmap source, int size)
        {
            var side = Math.Min(source.Width, source.Height);
            var sourceRect = SKRect.Create((source.Width - side) / 2f, (source.Height - side) / 2f, side, side);

            using var surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul))
                ?? throw new InvalidOperationException("Zeichenfläche konnte nicht erstellt werden.");
            using var image = SKImage.FromBitmap(source);

            surface.Canvas.Clear(SKColors.Transparent);
            surface.Canvas.DrawImage(image, sourceRect, SKRect.Create(size, size), new SKSamplingOptions(SKCubicResampler.Mitchell));

            return surface.Snapshot();
        }

        /// <summary>Dreht/spiegelt das Bild entsprechend der EXIF-Orientierung (z. B. Handyfotos im Hochformat).</summary>
        private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
        {
            float w = source.Width, h = source.Height;

            // x' = ScaleX*x + SkewX*y + TransX ; y' = SkewY*x + ScaleY*y + TransY
            var (matrix, swap) = origin switch
            {
                SKEncodedOrigin.TopRight => (new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1), false),
                SKEncodedOrigin.BottomRight => (new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1), false),
                SKEncodedOrigin.BottomLeft => (new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1), false),
                SKEncodedOrigin.LeftTop => (new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1), true),
                SKEncodedOrigin.RightTop => (new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1), true),
                SKEncodedOrigin.RightBottom => (new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1), true),
                SKEncodedOrigin.LeftBottom => (new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1), true),
                _ => (SKMatrix.Identity, false)
            };

            var target = new SKBitmap(new SKImageInfo(
                swap ? source.Height : source.Width,
                swap ? source.Width : source.Height,
                SKColorType.Rgba8888,
                SKAlphaType.Premul));

            using var canvas = new SKCanvas(target);
            using var image = SKImage.FromBitmap(source);
            canvas.SetMatrix(matrix);
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
            return target;
        }
    }
}
