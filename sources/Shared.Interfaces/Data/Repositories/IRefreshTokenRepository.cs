using Shared.Models.Entities.User;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IRefreshTokenRepository : IRepository<RefreshTokenEntity>
    {
        /// <summary>Lädt das Token inklusive zugehörigem User.</summary>
        Task<RefreshTokenEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
        Task<IReadOnlyList<RefreshTokenEntity>> GetActiveByUserIdAsync(long userId, CancellationToken ct = default);
    }
}
