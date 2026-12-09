using Logic.Shared.Images;
using Shared.Enums;
using Shared.Models.Internal.Profile;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;

namespace Tests.Unit.Common
{
    public class ImageSharpImageProcessorTests
    {
        private readonly ImageSharpImageProcessor _sut = new();

        private static MemoryStream CreateJpegWithGps(int width, int height)
        {
            using var image = new Image<Rgba32>(width, height, new Rgba32(200, 30, 30));
            image.Metadata.ExifProfile = new ExifProfile();
            image.Metadata.ExifProfile.SetValue(ExifTag.Software, "Darts-IQ-Test");
            image.Metadata.ExifProfile.SetValue(ExifTag.GPSLatitudeRef, "N");

            var stream = new MemoryStream();
            image.SaveAsJpeg(stream);
            stream.Position = 0;
            return stream;
        }

        [Fact]
        public async Task Process_ValidJpeg_ReturnsSquareWebpWithoutMetadata()
        {
            using var input = CreateJpegWithGps(1200, 800);

            var result = await _sut.ProcessProfilePictureAsync(input);

            Assert.Equal("image/webp", result.ContentType);
            Assert.Equal(".webp", result.FileExtension);

            using var output = Image.Load(result.Content);
            Assert.Equal(ImageSharpImageProcessor.ProfilePictureSize, output.Width);
            Assert.Equal(ImageSharpImageProcessor.ProfilePictureSize, output.Height);
            Assert.Null(output.Metadata.ExifProfile);
        }

        [Fact]
        public async Task Process_NotAnImage_ThrowsInvalidImage()
        {
            using var input = new MemoryStream("das ist kein bild"u8.ToArray());

            var ex = await Assert.ThrowsAsync<ProfileException>(() => _sut.ProcessProfilePictureAsync(input));

            Assert.Equal(ProfileErrorTypeEnum.InvalidImage, ex.ErrorType);
        }

        [Fact]
        public async Task Process_UnsupportedFormat_ThrowsInvalidImage()
        {
            using var image = new Image<Rgba32>(10, 10);
            using var input = new MemoryStream();
            image.SaveAsBmp(input);
            input.Position = 0;

            var ex = await Assert.ThrowsAsync<ProfileException>(() => _sut.ProcessProfilePictureAsync(input));

            Assert.Equal(ProfileErrorTypeEnum.InvalidImage, ex.ErrorType);
        }
    }
}
