using Shared.Models.Entities.User;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IPasswordResetTokenRepository : IRepository<PasswordResetTokenEntity>
    {
        /// <summary>Lädt den Token inklusive zugehörigem User.</summary>
        Task<PasswordResetTokenEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
        Task<IReadOnlyList<PasswordResetTokenEntity>> GetOpenByUserIdAsync(long userId, CancellationToken ct = default);
    }
}
