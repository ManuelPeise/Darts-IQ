using System.Text;
using Logic.Shared.Images;
using Shared.Enums;
using Shared.Models.Internal.Profile;
using SkiaSharp;

namespace Tests.Unit.Common
{
    public class SkiaImageProcessorTests
    {
        private readonly SkiaImageProcessor _sut = new();

        /// <summary>Minimales gültiges 1×1-GIF (Format ist nicht erlaubt).</summary>
        private static readonly byte[] TinyGif = Convert.FromBase64String("R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==");

        private static byte[] Encode(int width, int height, SKEncodedImageFormat format)
        {
            using var bitmap = new SKBitmap(width, height);
            bitmap.Erase(new SKColor(200, 30, 30));
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(format, 90);
            return data.ToArray();
        }

        /// <summary>Fügt direkt nach dem JPEG-Start (FF D8) ein APP1-EXIF-Segment ein.</summary>
        private static byte[] WithExifSegment(byte[] jpeg)
        {
            var payload = new List<byte>();
            payload.AddRange(Encoding.ASCII.GetBytes("Exif\0\0"));
            payload.AddRange(new byte[] { 0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00 }); // TIFF-Header, 0 Einträge
            payload.AddRange(Encoding.ASCII.GetBytes("GPS-SECRET-MARKER"));

            var length = payload.Count + 2;
            var segment = new List<byte> { 0xFF, 0xE1, (byte)(length >> 8), (byte)(length & 0xFF) };
            segment.AddRange(payload);

            return jpeg.Take(2).Concat(segment).Concat(jpeg.Skip(2)).ToArray();
        }

        private static bool Contains(byte[] haystack, string text)
            => Encoding.ASCII.GetString(haystack).Contains(text, StringComparison.Ordinal);

        [Fact]
        public async Task Process_ValidJpegWithExif_ReturnsSquareWebpWithoutMetadata()
        {
            var input = WithExifSegment(Encode(1200, 800, SKEncodedImageFormat.Jpeg));
            Assert.True(Contains(input, "GPS-SECRET-MARKER"));

            var result = await _sut.ProcessProfilePictureAsync(new MemoryStream(input));

            Assert.Equal("image/webp", result.ContentType);
            Assert.Equal(".webp", result.FileExtension);
            Assert.False(Contains(result.Content, "GPS-SECRET-MARKER"));
            Assert.False(Contains(result.Content, "EXIF"));
            Assert.False(Contains(result.Content, "Exif"));

            using var codec = SKCodec.Create(SKData.CreateCopy(result.Content));
            Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
            Assert.Equal(SkiaImageProcessor.ProfilePictureSize, codec.Info.Width);
            Assert.Equal(SkiaImageProcessor.ProfilePictureSize, codec.Info.Height);
        }

        [Fact]
        public async Task Process_Png_IsAccepted()
        {
            var result = await _sut.ProcessProfilePictureAsync(new MemoryStream(Encode(300, 600, SKEncodedImageFormat.Png)));

            Assert.Equal("image/webp", result.ContentType);
        }

        [Fact]
        public async Task Process_NotAnImage_ThrowsInvalidImage()
        {
            var ex = await Assert.ThrowsAsync<ProfileException>(() =>
                _sut.ProcessProfilePictureAsync(new MemoryStream("das ist kein bild"u8.ToArray())));

            Assert.Equal(ProfileErrorTypeEnum.InvalidImage, ex.ErrorType);
        }

        [Fact]
        public async Task Process_UnsupportedFormat_ThrowsInvalidImage()
        {
            var ex = await Assert.ThrowsAsync<ProfileException>(() =>
                _sut.ProcessProfilePictureAsync(new MemoryStream(TinyGif)));

            Assert.Equal(ProfileErrorTypeEnum.InvalidImage, ex.ErrorType);
        }
    }
}
