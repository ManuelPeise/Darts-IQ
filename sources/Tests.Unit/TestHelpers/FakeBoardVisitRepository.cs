using System.Linq.Expressions;
using Shared.Enums;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Device;

namespace Tests.Unit.TestHelpers
{
    /// <summary>Aufnahmen im Speicher; vergibt Ids wie die Datenbank.</summary>
    public sealed class FakeBoardVisitRepository : IBoardVisitRepository
    {
        public List<BoardVisitEntity> Visits { get; } = [];

        private void AssignIds()
        {
            foreach (var detection in Visits.SelectMany(v => v.Detections).Where(d => d.Id == 0).ToList())
            {
                detection.Id = Visits.SelectMany(v => v.Detections).Max(d => d.Id) + 1;
            }
        }

        public Task<IReadOnlyList<BoardVisitEntity>> GetUnfinishedAsync(long deviceId, CancellationToken ct = default)
        {
            AssignIds();
            return Task.FromResult<IReadOnlyList<BoardVisitEntity>>(
                Visits.Where(v => v.DeviceId == deviceId && v.Status != BoardVisitStatusEnum.Closed).OrderBy(v => v.Id).ToList());
        }

        public Task<BoardVisitEntity?> GetByRoundAsync(long deviceId, Guid roundId, CancellationToken ct = default)
            => Task.FromResult(Visits.FirstOrDefault(v => v.DeviceId == deviceId && v.RoundId == roundId));

        public Task<DartDetectionEntity?> GetDetectionAsync(long detectionId, CancellationToken ct = default)
            => Task.FromResult(Visits.SelectMany(v => v.Detections).FirstOrDefault(d => d.Id == detectionId));

        public Task<DartDetectionEntity?> GetDetectionByThrowIdAsync(Guid throwId, CancellationToken ct = default)
            => Task.FromResult(Visits.SelectMany(v => v.Detections).FirstOrDefault(d => d.ThrowId == throwId));

        public Task<IReadOnlyList<DartDetectionEntity>> GetCorrectionsAsync(long deviceId, DateTime after, int take, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<DartDetectionEntity>>(Visits.Where(v => v.DeviceId == deviceId).SelectMany(v => v.Detections)
                .Where(d => d.DetectedSegment != null && d.CorrectedAt > after).OrderBy(d => d.CorrectedAt).Take(take).ToList());

        public Task<bool> HasOpenAsync(long gameId, CancellationToken ct = default)
            => Task.FromResult(Visits.Any(v => v.GameId == gameId && v.Status != BoardVisitStatusEnum.Closed));

        public Task<BoardVisitEntity?> GetByIdAsync(long id, CancellationToken ct = default) => Task.FromResult(Visits.FirstOrDefault(v => v.Id == id));
        public Task<IReadOnlyList<BoardVisitEntity>> GetAllAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<BoardVisitEntity>>(Visits);
        public Task<IReadOnlyList<BoardVisitEntity>> FindAsync(Expression<Func<BoardVisitEntity, bool>> predicate, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<BoardVisitEntity>>(Visits.Where(predicate.Compile()).ToList());
        public Task<bool> AnyAsync(Expression<Func<BoardVisitEntity, bool>> predicate, CancellationToken ct = default) => Task.FromResult(Visits.Any(predicate.Compile()));

        public Task AddAsync(BoardVisitEntity entity, CancellationToken ct = default)
        {
            entity.Id = Visits.Count + 1;
            Visits.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(BoardVisitEntity entity)
        {
        }

        public void Remove(BoardVisitEntity entity) => Visits.Remove(entity);
    }
}
