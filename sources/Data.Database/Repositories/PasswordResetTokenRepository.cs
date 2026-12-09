using Microsoft.EntityFrameworkCore;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.User;

namespace Data.Database.Repositories
{
    public class PasswordResetTokenRepository : Repository<PasswordResetTokenEntity>, IPasswordResetTokenRepository
    {
        public PasswordResetTokenRepository(DartIqContext context) : base(context)
        {
        }

        public Task<PasswordResetTokenEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
            => DbSet.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        public async Task<IReadOnlyList<PasswordResetTokenEntity>> GetOpenByUserIdAsync(long userId, CancellationToken ct = default)
            => await DbSet.Where(t => t.UserId == userId && t.UsedAt == null).ToListAsync(ct);
    }
}
