using Microsoft.EntityFrameworkCore;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.User;

namespace Data.Database.Repositories
{
    public class AccountActivationTokenRepository : Repository<AccountActivationTokenEntity>, IAccountActivationTokenRepository
    {
        public AccountActivationTokenRepository(DartIqContext context) : base(context)
        {
        }

        public Task<AccountActivationTokenEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
            => DbSet.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        public async Task<IReadOnlyList<AccountActivationTokenEntity>> GetOpenByUserIdAsync(long userId, CancellationToken ct = default)
            => await DbSet.Where(t => t.UserId == userId && t.UsedAt == null).ToListAsync(ct);
    }
}
