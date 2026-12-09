using Shared.Models.External.Profile;
using Shared.Models.Internal.Profile;

namespace Shared.Interfaces.Logic.Administration
{
    public interface IProfileLogic
    {
        Task<UserProfileDto> GetProfileAsync(long userId, CancellationToken ct = default);

        Task<UserProfileDto> UpdateProfileAsync(long userId, UpdateProfileRequest request, CancellationToken ct = default);

        /// <summary>Verarbeitet ein neues Profilbild und speichert es in der Datenbank (ersetzt das alte).</summary>
        Task<UserProfileDto> UploadProfilePictureAsync(long userId, Stream content, long length, CancellationToken ct = default);

        Task<UserProfileDto> DeleteProfilePictureAsync(long userId, CancellationToken ct = default);

        /// <summary>Setzt Sichtbarkeit und freigegebene Felder des eigenen Profils.</summary>
        Task<UserProfileDto> UpdateVisibilityAsync(long userId, UpdateProfileVisibilityRequest request, CancellationToken ct = default);

        /// <summary>
        /// Profil eines Spielers aus Sicht des Betrachters (null = nicht angemeldet).
        /// Liefert null, wenn das Profil für den Betrachter nicht sichtbar ist.
        /// </summary>
        Task<PublicProfileDto?> GetPublicProfileAsync(long userId, long? viewerUserId, CancellationToken ct = default);

        /// <summary>Bilddaten zur Auslieferung, null wenn kein Bild vorhanden oder für den Betrachter nicht sichtbar.</summary>
        Task<ProfilePictureContent?> GetProfilePictureAsync(long userId, long? viewerUserId, CancellationToken ct = default);
    }
}
