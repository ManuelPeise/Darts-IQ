using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.User;
using Microsoft.EntityFrameworkCore;

namespace Data.Database.Repositories
{
    public class RefreshTokenRepository : Repository<RefreshTokenEntity>, IRefreshTokenRepository
    {
        public RefreshTokenRepository(DartIqContext context) : base(context)
        {
        }

        public Task<RefreshTokenEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
            => DbSet.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        public async Task<IReadOnlyList<RefreshTokenEntity>> GetActiveByUserIdAsync(long userId, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            return await DbSet
                .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now)
                .ToListAsync(ct);
        }
    }
}
