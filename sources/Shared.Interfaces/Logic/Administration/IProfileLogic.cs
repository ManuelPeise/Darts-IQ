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

        /// <summary>Bilddaten zur Auslieferung, null wenn der Benutzer kein Profilbild hat.</summary>
        Task<ProfilePictureContent?> GetProfilePictureAsync(long userId, CancellationToken ct = default);
    }
}
