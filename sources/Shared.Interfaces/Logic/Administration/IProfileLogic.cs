using Shared.Models.External.Profile;

namespace Shared.Interfaces.Logic.Administration
{
    public interface IProfileLogic
    {
        Task<UserProfileDto> GetProfileAsync(long userId, CancellationToken ct = default);

        Task<UserProfileDto> UpdateProfileAsync(long userId, UpdateProfileRequest request, CancellationToken ct = default);

        /// <summary>Verarbeitet und speichert ein neues Profilbild; das alte wird gelöscht.</summary>
        Task<UserProfileDto> UploadProfilePictureAsync(long userId, Stream content, long length, CancellationToken ct = default);

        Task<UserProfileDto> DeleteProfilePictureAsync(long userId, CancellationToken ct = default);
    }
}
