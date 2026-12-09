using Logic.Shared;
using Microsoft.Extensions.Options;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Administration;
using Shared.Interfaces.Services;
using Shared.Models.Entities.User;
using Shared.Models.External.Profile;
using Shared.Models.Internal.Profile;

namespace Logic.Administration
{
    public class ProfileLogic : ALogicBase, IProfileLogic
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IImageProcessor _imageProcessor;
        private readonly ProfileSettings _settings;

        public ProfileLogic(IUnitOfWork unitOfWork, IImageProcessor imageProcessor, IOptions<ProfileSettings> settings)
        {
            _unitOfWork = unitOfWork;
            _imageProcessor = imageProcessor;
            _settings = settings.Value;
        }

        public async Task<UserProfileDto> GetProfileAsync(long userId, CancellationToken ct = default)
            => ToDto(await GetOrCreateProfileAsync(userId, ct));

        public async Task<UserProfileDto> UpdateProfileAsync(long userId, UpdateProfileRequest request, CancellationToken ct = default)
        {
            ValidateDateOfBirth(request.DateOfBirth);

            var profile = await GetOrCreateProfileAsync(userId, ct);

            profile.DisplayName = Normalize(request.DisplayName);
            profile.FirstName = Normalize(request.FirstName);
            profile.LastName = Normalize(request.LastName);
            profile.DateOfBirth = request.DateOfBirth;
            profile.Country = Normalize(request.Country)?.ToUpperInvariant();
            profile.Bio = Normalize(request.Bio);

            await _unitOfWork.SaveChangesAsync(ct);
            return ToDto(profile);
        }

        public async Task<UserProfileDto> UploadProfilePictureAsync(long userId, Stream content, long length, CancellationToken ct = default)
        {
            if (length <= 0)
            {
                throw new ProfileException(ProfileErrorTypeEnum.InvalidImage, "Es wurde keine Datei übertragen.");
            }

            if (length > _settings.MaxPictureBytes)
            {
                throw new ProfileException(ProfileErrorTypeEnum.ImageTooLarge, $"Das Bild darf höchstens {_settings.MaxPictureSizeMb} MB groß sein.");
            }

            var profile = await GetOrCreateProfileAsync(userId, ct);

            // In den Speicher kopieren: Größe ist begrenzt und der Prozessor braucht einen seekbaren Stream.
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, ct);
            buffer.Position = 0;

            var image = await _imageProcessor.ProcessProfilePictureAsync(buffer, ct);

            var picture = await _unitOfWork.ProfilePictures.GetByUserIdAsync(userId, ct);
            if (picture == null)
            {
                picture = new UserProfilePictureEntity { UserId = userId };
                await _unitOfWork.ProfilePictures.AddAsync(picture, ct);
            }

            picture.Content = image.Content;
            picture.ContentType = image.ContentType;
            picture.SizeBytes = image.Content.Length;
            profile.ProfilePictureUpdatedAt = DateTime.UtcNow;

            await _unitOfWork.SaveChangesAsync(ct);
            return ToDto(profile);
        }

        public async Task<UserProfileDto> DeleteProfilePictureAsync(long userId, CancellationToken ct = default)
        {
            var profile = await GetOrCreateProfileAsync(userId, ct);
            var picture = await _unitOfWork.ProfilePictures.GetByUserIdAsync(userId, ct);

            if (picture != null || profile.ProfilePictureUpdatedAt != null)
            {
                if (picture != null)
                {
                    _unitOfWork.ProfilePictures.Remove(picture);
                }

                profile.ProfilePictureUpdatedAt = null;
                await _unitOfWork.SaveChangesAsync(ct);
            }

            return ToDto(profile);
        }

        public async Task<UserProfileDto> UpdateVisibilityAsync(long userId, UpdateProfileVisibilityRequest request, CancellationToken ct = default)
        {
            if (!Enum.IsDefined(request.Visibility))
            {
                throw new ProfileException(ProfileErrorTypeEnum.InvalidProfileData, "Ungültige Sichtbarkeit.");
            }

            var profile = await GetOrCreateProfileAsync(userId, ct);
            var sharedFields = request.SharedFields.ToFlags();

            if (profile.Visibility != request.Visibility || profile.SharedFields != sharedFields)
            {
                profile.Visibility = request.Visibility;
                profile.SharedFields = sharedFields;
                profile.VisibilityChangedAt = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync(ct);
            }

            return ToDto(profile);
        }

        public async Task<PublicProfileDto?> GetPublicProfileAsync(long userId, long? viewerUserId, CancellationToken ct = default)
        {
            var profile = await _unitOfWork.Profiles.GetByUserIdAsync(userId, ct);

            if (profile == null || !ProfileVisibilityRules.CanView(profile, viewerUserId))
            {
                return null;
            }

            bool Can(ProfileFieldEnum field) => ProfileVisibilityRules.CanSeeField(profile, viewerUserId, field);

            var dto = new PublicProfileDto
            {
                UserId = profile.UserId,
                DisplayName = profile.DisplayName ?? profile.User.Username,
                FirstName = Can(ProfileFieldEnum.RealName) ? profile.FirstName : null,
                LastName = Can(ProfileFieldEnum.RealName) ? profile.LastName : null,
                DateOfBirth = Can(ProfileFieldEnum.DateOfBirth) ? profile.DateOfBirth : null,
                Country = Can(ProfileFieldEnum.Country) ? profile.Country : null,
                Bio = Can(ProfileFieldEnum.Bio) ? profile.Bio : null
            };

            if (profile.DateOfBirth is { } dateOfBirth && (Can(ProfileFieldEnum.Age) || Can(ProfileFieldEnum.DateOfBirth)))
            {
                dto.Age = ProfileVisibilityRules.CalculateAge(dateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow));
            }

            if (profile.ProfilePictureUpdatedAt is { } pictureUpdatedAt && Can(ProfileFieldEnum.ProfilePicture))
            {
                dto.ProfilePictureUrl = BuildPictureUrl(profile.UserId, pictureUpdatedAt);
            }

            return dto;
        }

        public async Task<ProfilePictureContent?> GetProfilePictureAsync(long userId, long? viewerUserId, CancellationToken ct = default)
        {
            var profile = await _unitOfWork.Profiles.GetByUserIdAsync(userId, ct);

            if (profile == null || !ProfileVisibilityRules.CanSeeField(profile, viewerUserId, ProfileFieldEnum.ProfilePicture))
            {
                return null;
            }

            var picture = await _unitOfWork.ProfilePictures.GetByUserIdAsync(userId, ct);

            return picture == null
                ? null
                : new ProfilePictureContent(
                    picture.Content,
                    picture.ContentType,
                    picture.UpdatedAt ?? picture.CreatedAt,
                    ProfileVisibilityRules.IsPictureAnonymouslyVisible(profile));
        }

        /// <summary>Lädt das Profil; für Benutzer ohne Profil (z. B. Altbestand) wird es angelegt.</summary>
        private async Task<UserProfileEntity> GetOrCreateProfileAsync(long userId, CancellationToken ct)
        {
            var profile = await _unitOfWork.Profiles.GetByUserIdAsync(userId, ct);
            if (profile != null)
            {
                return profile;
            }

            var user = await _unitOfWork.Users.GetByIdAsync(userId, ct)
                ?? throw new ProfileException(ProfileErrorTypeEnum.ProfileNotFound, "Benutzer nicht gefunden.");

            profile = new UserProfileEntity { User = user, UserId = user.Id, DisplayName = user.Username };
            await _unitOfWork.Profiles.AddAsync(profile, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return profile;
        }

        private static void ValidateDateOfBirth(DateOnly? dateOfBirth)
        {
            if (dateOfBirth is not { } date)
            {
                return;
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (date > today || date < today.AddYears(-120))
            {
                throw new ProfileException(ProfileErrorTypeEnum.InvalidProfileData, "Das Geburtsdatum ist ungültig.");
            }
        }

        private static string? Normalize(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        /// <summary>Pfad zum Bild mit Versions-Parameter: neues Bild = neue URL, damit Browser-Caches nicht stören.</summary>
        public static string BuildPictureUrl(long userId, DateTime updatedAt)
            => $"/api/Profile/Picture/{userId}?v={updatedAt.Ticks}";

        private static UserProfileDto ToDto(UserProfileEntity profile) => new()
        {
            UserId = profile.UserId,
            Username = profile.User.Username,
            DisplayName = profile.DisplayName,
            FirstName = profile.FirstName,
            LastName = profile.LastName,
            DateOfBirth = profile.DateOfBirth,
            Country = profile.Country,
            Bio = profile.Bio,
            ProfilePictureUrl = profile.ProfilePictureUpdatedAt is { } updatedAt ? BuildPictureUrl(profile.UserId, updatedAt) : null,
            ProfilePictureUpdatedAt = profile.ProfilePictureUpdatedAt,
            Visibility = profile.Visibility,
            SharedFields = profile.SharedFields.ToFieldList(),
            VisibilityChangedAt = profile.VisibilityChangedAt
        };
    }
}
