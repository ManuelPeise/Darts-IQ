using Shared.Models.Entities.Game;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IPlayerLegStatsRepository : IRepository<PlayerLegStatsEntity>
    {
        Task<IReadOnlyList<PlayerLegStatsEntity>> GetByGameAsync(long gameId, CancellationToken ct = default);
    }
}
