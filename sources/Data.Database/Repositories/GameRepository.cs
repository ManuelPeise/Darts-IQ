using Microsoft.EntityFrameworkCore;
using Shared.Enums;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Game;

namespace Data.Database.Repositories
{
    public class GameRepository : Repository<GameEntity>, IGameRepository
    {
        public GameRepository(DartIqContext context) : base(context)
        {
        }

        public Task<long?> GetVersionAsync(long gameId, CancellationToken ct = default)
            => DbSet.Where(g => g.Id == gameId).Select(g => (long?)g.Version).FirstOrDefaultAsync(ct);

        public async Task<IReadOnlyList<GameAnnouncementEntity>> GetAnnouncementsAsync(long gameId, int after, CancellationToken ct = default)
            => await Context.Set<GameAnnouncementEntity>()
                .AsNoTracking()
                .Where(a => a.GameId == gameId && a.Sequence > after)
                .OrderBy(a => a.Sequence)
                .ToListAsync(ct);

        public Task<GameEntity?> GetWithDetailsAsync(long gameId, CancellationToken ct = default)
            => DbSet
                .Include(g => g.Participants).ThenInclude(p => p.User)
                .Include(g => g.Darts)
                .AsSplitQuery()
                .FirstOrDefaultAsync(g => g.Id == gameId, ct);

        public async Task<IReadOnlyList<GameEntity>> GetFinishedX01ForBotAsync(long botId, int take, CancellationToken ct = default)
            => await DbSet
                .Where(g => g.Mode == GameModeEnum.X01 && g.Status == GameStatusEnum.Finished && g.Participants.Any(p => p.BotId == botId))
                .OrderByDescending(g => g.FinishedAt)
                .Take(take)
                .Include(g => g.Participants)
                .Include(g => g.Darts)
                .AsSplitQuery()
                .ToListAsync(ct);

        public async Task<IReadOnlyList<GameEntity>> GetFinishedX01WithDartsAsync(long userId, int take, CancellationToken ct = default)
            => await DbSet
                .Where(g => g.Mode == GameModeEnum.X01 && g.Status == GameStatusEnum.Finished && g.Participants.Any(p => p.UserId == userId))
                .OrderByDescending(g => g.FinishedAt)
                .Take(take)
                .Include(g => g.Participants)
                .Include(g => g.Darts)
                .AsSplitQuery()
                .ToListAsync(ct);

        public async Task<IReadOnlyList<GameEntity>> GetActiveOnlineForUserAsync(long userId, CancellationToken ct = default)
            => await DbSet
                .Where(g => g.Kind == GameKindEnum.Match
                            && g.Status == GameStatusEnum.InProgress
                            && g.Participants.Any(p => p.UserId == userId)
                            && g.Participants.Count(p => p.UserId != null) > 1)
                .Include(g => g.Participants).ThenInclude(p => p.User)
                .Include(g => g.Darts)
                .OrderByDescending(g => g.CreatedAt)
                .AsSplitQuery()
                .ToListAsync(ct);

        public async Task<(IReadOnlyList<GameEntity> Items, int TotalCount)> GetForUserAsync(long userId, GameKindEnum? kind, int skip, int take, CancellationToken ct = default)
        {
            var query = DbSet.Where(g => g.CreatedByUserId == userId || g.Participants.Any(p => p.UserId == userId));
            if (kind is { } k)
            {
                query = query.Where(g => g.Kind == k);
            }

            var total = await query.CountAsync(ct);
            var items = await query
                .Include(g => g.Participants).ThenInclude(p => p.User)
                .OrderByDescending(g => g.CreatedAt)
                .Skip(skip)
                .Take(take)
                .AsSplitQuery()
                .ToListAsync(ct);

            return (items, total);
        }
    }
}
