using Logic.Administration;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Enums;
using Shared.Interfaces.Services;
using Shared.Models.Entities.User;
using Shared.Models.External.Profile;
using Shared.Models.Internal.Files;
using Shared.Models.Internal.Profile;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Administration
{
    public class ProfileLogicTests
    {
        private readonly FakeUnitOfWork _uow = new();
        private readonly IFileStorage _storage = Substitute.For<IFileStorage>();
        private readonly IImageProcessor _images = Substitute.For<IImageProcessor>();
        private readonly ProfileLogic _sut;
        private readonly UserEntity _user = TestUsers.Create(id: 7);

        public ProfileLogicTests()
        {
            _sut = new ProfileLogic(_uow.UnitOfWork, _storage, _images, TestSettings.Profile(), NullLogger<ProfileLogic>.Instance);
            _storage.GetReadUrlAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
                .Returns(ci => $"https://s3.test/{ci.Arg<string>()}?sig=x");
            _images.ProcessProfilePictureAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
                .Returns(new ProcessedImage(new byte[] { 1, 2, 3 }, "image/webp", ".webp"));
        }

        private UserProfileEntity GivenProfile(string? pictureKey = null)
        {
            var profile = new UserProfileEntity { User = _user, UserId = _user.Id, DisplayName = "testuser", ProfilePictureKey = pictureKey };
            _uow.Profiles.GetByUserIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(profile);
            return profile;
        }

        private static Stream Bytes(int count) => new MemoryStream(new byte[count]);

        [Fact]
        public async Task GetProfile_Missing_CreatesProfileWithUsernameAsDisplayName()
        {
            _uow.Users.GetByIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(_user);

            var dto = await _sut.GetProfileAsync(_user.Id);

            Assert.Equal("testuser", dto.DisplayName);
            await _uow.Profiles.Received(1).AddAsync(Arg.Is<UserProfileEntity>(p => p.UserId == _user.Id), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task GetProfile_WithPicture_ReturnsSignedUrl()
        {
            GivenProfile("profile-pictures/7/abc.webp");

            var dto = await _sut.GetProfileAsync(_user.Id);

            Assert.Equal("https://s3.test/profile-pictures/7/abc.webp?sig=x", dto.ProfilePictureUrl);
        }

        [Fact]
        public async Task UpdateProfile_TrimsAndNormalizesValues()
        {
            var profile = GivenProfile();

            await _sut.UpdateProfileAsync(_user.Id, new UpdateProfileRequest
            {
                DisplayName = "  The Power ", FirstName = " ", Country = "de", DateOfBirth = new DateOnly(1990, 5, 17)
            });

            Assert.Equal("The Power", profile.DisplayName);
            Assert.Null(profile.FirstName);
            Assert.Equal("DE", profile.Country);
            Assert.Equal(new DateOnly(1990, 5, 17), profile.DateOfBirth);
        }

        [Fact]
        public async Task UpdateProfile_BirthDateInFuture_Throws()
        {
            GivenProfile();

            var ex = await Assert.ThrowsAsync<ProfileException>(() => _sut.UpdateProfileAsync(_user.Id,
                new UpdateProfileRequest { DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1) }));

            Assert.Equal(ProfileErrorTypeEnum.InvalidProfileData, ex.ErrorType);
        }

        [Fact]
        public async Task UploadPicture_TooLarge_ThrowsWithoutProcessing()
        {
            GivenProfile();

            var ex = await Assert.ThrowsAsync<ProfileException>(() =>
                _sut.UploadProfilePictureAsync(_user.Id, Bytes(10), 6L * 1024 * 1024));

            Assert.Equal(ProfileErrorTypeEnum.ImageTooLarge, ex.ErrorType);
            await _images.DidNotReceiveWithAnyArgs().ProcessProfilePictureAsync(default!, default);
            await _storage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, default);
        }

        [Fact]
        public async Task UploadPicture_StoresProcessedImageAndDeletesOldOne()
        {
            var profile = GivenProfile("profile-pictures/7/old.webp");

            var dto = await _sut.UploadProfilePictureAsync(_user.Id, Bytes(100), 100);

            Assert.StartsWith("profile-pictures/7/", profile.ProfilePictureKey);
            Assert.EndsWith(".webp", profile.ProfilePictureKey);
            Assert.NotEqual("profile-pictures/7/old.webp", profile.ProfilePictureKey);
            Assert.NotNull(dto.ProfilePictureUrl);
            await _storage.Received(1).UploadAsync(profile.ProfilePictureKey!, Arg.Any<Stream>(), "image/webp", Arg.Any<CancellationToken>());
            await _storage.Received(1).DeleteAsync("profile-pictures/7/old.webp", Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task UploadPicture_SaveFails_DeletesUploadedObject()
        {
            GivenProfile();
            _uow.UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns<int>(_ => throw new InvalidOperationException("DB down"));

            await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.UploadProfilePictureAsync(_user.Id, Bytes(100), 100));

            await _storage.Received(1).DeleteAsync(Arg.Is<string>(k => k.StartsWith("profile-pictures/7/")), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task DeletePicture_RemovesKeyAndObject()
        {
            var profile = GivenProfile("profile-pictures/7/old.webp");

            var dto = await _sut.DeleteProfilePictureAsync(_user.Id);

            Assert.Null(profile.ProfilePictureKey);
            Assert.Null(dto.ProfilePictureUrl);
            await _storage.Received(1).DeleteAsync("profile-pictures/7/old.webp", Arg.Any<CancellationToken>());
        }
    }
}
