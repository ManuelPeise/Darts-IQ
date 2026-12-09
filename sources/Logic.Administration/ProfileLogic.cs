using Logic.Shared;
using Microsoft.Extensions.Logging;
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
        private const string ProfilePictureFolder = "profile-pictures";

        private readonly IUnitOfWork _unitOfWork;
        private readonly IFileStorage _fileStorage;
        private readonly IImageProcessor _imageProcessor;
        private readonly ProfileSettings _settings;
        private readonly ILogger<ProfileLogic> _logger;

        public ProfileLogic(
            IUnitOfWork unitOfWork,
            IFileStorage fileStorage,
            IImageProcessor imageProcessor,
            IOptions<ProfileSettings> settings,
            ILogger<ProfileLogic> logger)
        {
            _unitOfWork = unitOfWork;
            _fileStorage = fileStorage;
            _imageProcessor = imageProcessor;
            _settings = settings.Value;
            _logger = logger;
        }

        public async Task<UserProfileDto> GetProfileAsync(long userId, CancellationToken ct = default)
        {
            var profile = await GetOrCreateProfileAsync(userId, ct);
            return await ToDtoAsync(profile, ct);
        }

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
            return await ToDtoAsync(profile, ct);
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

            var newKey = $"{ProfilePictureFolder}/{userId}/{Guid.NewGuid():N}{image.FileExtension}";
            using (var upload = new MemoryStream(image.Content, writable: false))
            {
                await _fileStorage.UploadAsync(newKey, upload, image.ContentType, ct);
            }

            var oldKey = profile.ProfilePictureKey;
            profile.ProfilePictureKey = newKey;
            profile.ProfilePictureUpdatedAt = DateTime.UtcNow;

            try
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
            catch
            {
                // DB-Update fehlgeschlagen: hochgeladenes Objekt nicht verwaist zurücklassen.
                await TryDeleteAsync(newKey);
                throw;
            }

            if (oldKey != null)
            {
                await TryDeleteAsync(oldKey);
            }

            return await ToDtoAsync(profile, ct);
        }

        public async Task<UserProfileDto> DeleteProfilePictureAsync(long userId, CancellationToken ct = default)
        {
            var profile = await GetOrCreateProfileAsync(userId, ct);
            var oldKey = profile.ProfilePictureKey;

            if (oldKey != null)
            {
                profile.ProfilePictureKey = null;
                profile.ProfilePictureUpdatedAt = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync(ct);
                await TryDeleteAsync(oldKey);
            }

            return await ToDtoAsync(profile, ct);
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

        private async Task TryDeleteAsync(string key)
        {
            try
            {
                await _fileStorage.DeleteAsync(key);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Objekt {Key} konnte nicht aus dem Speicher gelöscht werden.", key);
            }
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

        private async Task<UserProfileDto> ToDtoAsync(UserProfileEntity profile, CancellationToken ct) => new()
        {
            UserId = profile.UserId,
            Username = profile.User.Username,
            DisplayName = profile.DisplayName,
            FirstName = profile.FirstName,
            LastName = profile.LastName,
            DateOfBirth = profile.DateOfBirth,
            Country = profile.Country,
            Bio = profile.Bio,
            ProfilePictureUrl = profile.ProfilePictureKey == null
                ? null
                : await _fileStorage.GetReadUrlAsync(profile.ProfilePictureKey, TimeSpan.FromMinutes(_settings.PictureUrlMinutes), ct),
            ProfilePictureUpdatedAt = profile.ProfilePictureUpdatedAt
        };
    }
}
