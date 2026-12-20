using Microsoft.EntityFrameworkCore;
using Shared.Enums;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Game;
using Shared.Models.Internal.Statistics;

namespace Data.Database.Repositories
{
    public class StatisticsRepository : IStatisticsRepository
    {
        private readonly DartIqContext _context;

        public StatisticsRepository(DartIqContext context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<PlayerLegStatsEntity>> GetX01LegStatsAsync(long userId, StatisticsFilter filter, CancellationToken ct = default)
            => await ApplyGameFilter(
                    _context.PlayerLegStats.AsNoTracking()
                        .Include(s => s.Game).ThenInclude(g => g.Participants)
                        .Where(s => s.UserId == userId && s.Game.Mode == GameModeEnum.X01),
                    filter)
                .AsSplitQuery()
                .ToListAsync(ct);

        public async Task<IReadOnlyList<GameEntity>> GetGamesAsync(long userId, StatisticsFilter filter, CancellationToken ct = default)
        {
            var query = _context.Games.AsNoTracking()
                .Include(g => g.Participants).ThenInclude(p => p.User)
                .Include(g => g.Darts)
                .Where(g => g.Participants.Any(p => p.UserId == userId && p.Type == ParticipantTypeEnum.User));

            if (filter.Mode is { } mode)
            {
                query = query.Where(g => g.Mode == mode);
            }

            if (filter.Kind is { } kind)
            {
                query = query.Where(g => g.Kind == kind);
            }

            if (filter.From is { } from)
            {
                query = query.Where(g => g.CreatedAt >= from);
            }

            if (filter.To is { } to)
            {
                query = query.Where(g => g.CreatedAt < to);
            }

            if (filter.ExcludeBotGames)
            {
                query = query.Where(g => !g.Participants.Any(p => p.Type == ParticipantTypeEnum.Bot));
            }

            return await query.OrderBy(g => g.CreatedAt).AsSplitQuery().ToListAsync(ct);
        }

        public async Task<IReadOnlyList<DartPosition>> GetDartPositionsAsync(long userId, CancellationToken ct = default)
            => await _context.DartDetections.AsNoTracking()
                .Where(d => d.BookedThrowId != null && d.PositionXMm != null && d.PositionYMm != null
                            && _context.GameParticipants.Any(p => p.Id == d.Visit.ParticipantId && p.UserId == userId))
                .Select(d => new DartPosition(d.BookedThrowId!.Value, d.PositionXMm!.Value, d.PositionYMm!.Value))
                .ToListAsync(ct);

        private static IQueryable<PlayerLegStatsEntity> ApplyGameFilter(IQueryable<PlayerLegStatsEntity> query, StatisticsFilter filter)
        {
            if (filter.Kind is { } kind)
            {
                query = query.Where(s => s.Game.Kind == kind);
            }

            if (filter.From is { } from)
            {
                query = query.Where(s => s.Game.CreatedAt >= from);
            }

            if (filter.To is { } to)
            {
                query = query.Where(s => s.Game.CreatedAt < to);
            }

            if (filter.ExcludeBotGames)
            {
                query = query.Where(s => !s.Game.Participants.Any(p => p.Type == ParticipantTypeEnum.Bot));
            }

            return query;
        }
    }
}
