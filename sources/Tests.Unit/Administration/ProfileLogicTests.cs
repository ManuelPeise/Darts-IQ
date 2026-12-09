using Logic.Administration;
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
        private static readonly byte[] ProcessedBytes = { 1, 2, 3, 4 };

        private readonly FakeUnitOfWork _uow = new();
        private readonly IImageProcessor _images = Substitute.For<IImageProcessor>();
        private readonly ProfileLogic _sut;
        private readonly UserEntity _user = TestUsers.Create(id: 7);

        public ProfileLogicTests()
        {
            _sut = new ProfileLogic(_uow.UnitOfWork, _images, TestSettings.Profile());
            _images.ProcessProfilePictureAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
                .Returns(new ProcessedImage(ProcessedBytes, "image/webp", ".webp"));
        }

        private UserProfileEntity GivenProfile(DateTime? pictureUpdatedAt = null)
        {
            var profile = new UserProfileEntity { User = _user, UserId = _user.Id, DisplayName = "testuser", ProfilePictureUpdatedAt = pictureUpdatedAt };
            _uow.Profiles.GetByUserIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(profile);
            return profile;
        }

        private UserProfilePictureEntity GivenPicture()
        {
            var picture = new UserProfilePictureEntity
            {
                UserId = _user.Id, Content = new byte[] { 9, 9 }, ContentType = "image/webp", SizeBytes = 2,
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            };
            _uow.ProfilePictures.GetByUserIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(picture);
            return picture;
        }

        private static Stream Bytes(int count) => new MemoryStream(new byte[count]);

        [Fact]
        public async Task GetProfile_Missing_CreatesProfileWithUsernameAsDisplayName()
        {
            _uow.Users.GetByIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(_user);

            var dto = await _sut.GetProfileAsync(_user.Id);

            Assert.Equal("testuser", dto.DisplayName);
            Assert.Null(dto.ProfilePictureUrl);
            await _uow.Profiles.Received(1).AddAsync(Arg.Is<UserProfileEntity>(p => p.UserId == _user.Id), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task GetProfile_WithPicture_ReturnsVersionedPictureUrl()
        {
            var updatedAt = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
            GivenProfile(updatedAt);

            var dto = await _sut.GetProfileAsync(_user.Id);

            Assert.Equal($"/api/Profile/Picture/7?v={updatedAt.Ticks}", dto.ProfilePictureUrl);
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
            await _uow.ProfilePictures.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        }

        [Fact]
        public async Task UploadPicture_FirstPicture_StoresProcessedBytesInDatabase()
        {
            var profile = GivenProfile();
            UserProfilePictureEntity? added = null;
            await _uow.ProfilePictures.AddAsync(Arg.Do<UserProfilePictureEntity>(p => added = p), Arg.Any<CancellationToken>());

            var dto = await _sut.UploadProfilePictureAsync(_user.Id, Bytes(100), 100);

            Assert.NotNull(added);
            Assert.Equal(ProcessedBytes, added!.Content);
            Assert.Equal("image/webp", added.ContentType);
            Assert.Equal(ProcessedBytes.Length, added.SizeBytes);
            Assert.NotNull(profile.ProfilePictureUpdatedAt);
            Assert.NotNull(dto.ProfilePictureUrl);
        }

        [Fact]
        public async Task UploadPicture_ExistingPicture_ReplacesContent()
        {
            GivenProfile(DateTime.UtcNow.AddDays(-1));
            var picture = GivenPicture();

            await _sut.UploadProfilePictureAsync(_user.Id, Bytes(100), 100);

            Assert.Equal(ProcessedBytes, picture.Content);
            await _uow.ProfilePictures.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        }

        [Fact]
        public async Task DeletePicture_RemovesPictureAndResetsTimestamp()
        {
            var profile = GivenProfile(DateTime.UtcNow);
            var picture = GivenPicture();

            var dto = await _sut.DeleteProfilePictureAsync(_user.Id);

            _uow.ProfilePictures.Received(1).Remove(picture);
            Assert.Null(profile.ProfilePictureUpdatedAt);
            Assert.Null(dto.ProfilePictureUrl);
        }

        [Fact]
        public async Task GetPicture_None_ReturnsNull()
            => Assert.Null(await _sut.GetProfilePictureAsync(_user.Id));

        [Fact]
        public async Task GetPicture_Existing_ReturnsContent()
        {
            var picture = GivenPicture();

            var result = await _sut.GetProfilePictureAsync(_user.Id);

            Assert.NotNull(result);
            Assert.Equal(picture.Content, result!.Content);
            Assert.Equal("image/webp", result.ContentType);
            Assert.Equal(picture.CreatedAt, result.UpdatedAt);
        }
    }
}
