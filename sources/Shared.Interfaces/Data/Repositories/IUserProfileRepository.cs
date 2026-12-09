using Shared.Models.Entities.User;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IUserProfileRepository : IRepository<UserProfileEntity>
    {
        /// <summary>Lädt das Profil inklusive zugehörigem User.</summary>
        Task<UserProfileEntity?> GetByUserIdAsync(long userId, CancellationToken ct = default);
    }
}
