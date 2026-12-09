using Microsoft.EntityFrameworkCore;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Game;

namespace Data.Database.Repositories
{
    public class PlayerLegStatsRepository : Repository<PlayerLegStatsEntity>, IPlayerLegStatsRepository
    {
        public PlayerLegStatsRepository(DartIqContext context) : base(context)
        {
        }

        public async Task<IReadOnlyList<PlayerLegStatsEntity>> GetByGameAsync(long gameId, CancellationToken ct = default)
            => await DbSet.Where(s => s.GameId == gameId).ToListAsync(ct);
    }
}
