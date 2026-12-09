using Shared.Enums;
using Shared.Interfaces.Services;
using Shared.Models.Internal.Files;
using Shared.Models.Internal.Profile;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace Logic.Shared.Images
{
    public class ImageSharpImageProcessor : IImageProcessor
    {
        public const int ProfilePictureSize = 512;

        /// <summary>Schutz vor "Decompression Bombs": max. 40 Megapixel.</summary>
        private const long MaxPixels = 40_000_000;

        private static readonly HashSet<string> AllowedFormats = new(StringComparer.OrdinalIgnoreCase) { "JPEG", "PNG", "WEBP" };

        private const string InvalidImageMessage = "Die Datei ist kein gültiges Bild (erlaubt: JPEG, PNG, WebP).";

        public async Task<ProcessedImage> ProcessProfilePictureAsync(Stream input, CancellationToken ct = default)
        {
            try
            {
                // Format am Inhalt erkennen – Dateiendung und Content-Type des Clients sind irrelevant.
                var info = await Image.IdentifyAsync(input, ct);
                var format = info.Metadata.DecodedImageFormat?.Name;

                if (format == null || !AllowedFormats.Contains(format))
                {
                    throw new ProfileException(ProfileErrorTypeEnum.InvalidImage, InvalidImageMessage);
                }

                if ((long)info.Width * info.Height > MaxPixels)
                {
                    throw new ProfileException(ProfileErrorTypeEnum.ImageTooLarge, "Das Bild hat zu viele Pixel (max. 40 Megapixel).");
                }

                input.Position = 0;
                using var image = await Image.LoadAsync(input, ct);

                image.Mutate(x => x
                    .AutoOrient()
                    .Resize(new ResizeOptions
                    {
                        Size = new Size(ProfilePictureSize, ProfilePictureSize),
                        Mode = ResizeMode.Crop
                    }));

                // Alle Metadaten entfernen (EXIF inkl. GPS, IPTC, XMP).
                image.Metadata.ExifProfile = null;
                image.Metadata.IptcProfile = null;
                image.Metadata.XmpProfile = null;

                using var output = new MemoryStream();
                await image.SaveAsWebpAsync(output, new WebpEncoder { Quality = 85 }, ct);

                return new ProcessedImage(output.ToArray(), "image/webp", ".webp");
            }
            catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
            {
                throw new ProfileException(ProfileErrorTypeEnum.InvalidImage, InvalidImageMessage, ex);
            }
        }
    }
}
