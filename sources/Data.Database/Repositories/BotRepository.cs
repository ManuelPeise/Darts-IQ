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

        public async Task AddHistoryAsync(BotHistoryEntity entry, CancellationToken ct = default)
            => await Context.Set<BotHistoryEntity>().AddAsync(entry, ct);

        public Task<bool> HasLearnedFromAsync(long botId, long gameId, CancellationToken ct = default)
            => Context.Set<BotHistoryEntity>().AnyAsync(h => h.BotId == botId && h.GameId == gameId, ct);

        public async Task<IReadOnlyList<BotHistoryEntity>> GetHistoryAsync(long botId, int take, CancellationToken ct = default)
            => await Context.Set<BotHistoryEntity>()
                .Where(h => h.BotId == botId)
                .OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id)
                .Take(take)
                .ToListAsync(ct);
    }
}
