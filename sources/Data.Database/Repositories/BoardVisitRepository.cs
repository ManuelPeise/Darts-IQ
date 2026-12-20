using Microsoft.EntityFrameworkCore;
using Shared.Enums;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Device;

namespace Data.Database.Repositories
{
    public class BoardVisitRepository : Repository<BoardVisitEntity>, IBoardVisitRepository
    {
        public BoardVisitRepository(DartIqContext context) : base(context)
        {
        }

        public async Task<IReadOnlyList<BoardVisitEntity>> GetUnfinishedAsync(long deviceId, CancellationToken ct = default)
            => await DbSet
                .Include(v => v.Detections)
                .Where(v => v.DeviceId == deviceId && v.Status != BoardVisitStatusEnum.Closed)
                .OrderBy(v => v.Id)
                .ToListAsync(ct);

        public Task<BoardVisitEntity?> GetByRoundAsync(long deviceId, Guid roundId, CancellationToken ct = default)
            => DbSet.Include(v => v.Detections).FirstOrDefaultAsync(v => v.DeviceId == deviceId && v.RoundId == roundId, ct);

        public Task<DartDetectionEntity?> GetDetectionAsync(long detectionId, CancellationToken ct = default)
            => Context.Set<DartDetectionEntity>()
                .Include(d => d.Visit).ThenInclude(v => v.Detections)
                .FirstOrDefaultAsync(d => d.Id == detectionId, ct);

        public Task<DartDetectionEntity?> GetDetectionByThrowIdAsync(Guid throwId, CancellationToken ct = default)
            => Context.Set<DartDetectionEntity>().Include(d => d.Visit).FirstOrDefaultAsync(d => d.ThrowId == throwId, ct);

        public async Task<IReadOnlyList<DartDetectionEntity>> GetCorrectionsAsync(long deviceId, DateTime after, int take, CancellationToken ct = default)
            => await Context.Set<DartDetectionEntity>()
                .Where(d => d.Visit.DeviceId == deviceId && d.DetectedSegment != null && d.CorrectedAt > after)
                .OrderBy(d => d.CorrectedAt)
                .Take(take)
                .ToListAsync(ct);

        public Task<bool> HasOpenAsync(long gameId, CancellationToken ct = default)
            => DbSet.AnyAsync(v => v.GameId == gameId && v.Status != BoardVisitStatusEnum.Closed, ct);
    }
}
