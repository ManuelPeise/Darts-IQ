using Shared.Models.Entities.User;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IAccountActivationTokenRepository : IRepository<AccountActivationTokenEntity>
    {
        /// <summary>Lädt den Token inklusive zugehörigem User.</summary>
        Task<AccountActivationTokenEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
        Task<IReadOnlyList<AccountActivationTokenEntity>> GetOpenByUserIdAsync(long userId, CancellationToken ct = default);
    }
}
