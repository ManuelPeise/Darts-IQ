using Microsoft.EntityFrameworkCore;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Bot;

namespace Data.Database.Repositories
{
    public class BotRepository : Repository<BotEntity>, IBotRepository
    {
        public BotRepository(DartIqContext context) : base(context)
        {
        }

        public async Task<IReadOnlyList<BotEntity>> GetOwnedAsync(long ownerUserId, CancellationToken ct = default)
            => await DbSet.Where(b => b.OwnerUserId == ownerUserId).OrderBy(b => b.Name).ToListAsync(ct);

        public Task<int> CountOwnedAsync(long ownerUserId, CancellationToken ct = default)
            => DbSet.CountAsync(b => b.OwnerUserId == ownerUserId, ct);
    }
}
