using System.Collections.Concurrent;
using Shared.Enums;
using Shared.Interfaces.Services;
using Shared.Models.Internal.Device;

namespace Logic.Devices
{
    /// <summary>Zustand der Kameras im Speicher (Singleton).</summary>
    public sealed class SensorStatusTracker : ISensorStatusTracker
    {
        private readonly ConcurrentDictionary<long, SensorLiveStatus> _entries = new();
        private readonly ConcurrentDictionary<long, (Guid Id, DateTime At)> _emptyBoard = new();
        private readonly TimeProvider _time;

        public SensorStatusTracker(TimeProvider time)
        {
            _time = time;
        }

        public bool Report(long sensorId, SensorStateEnum state, string? problem)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var previous = Get(sensorId);
            _entries[sensorId] = new SensorLiveStatus(state, problem, now);

            return previous == null
                   || !previous.IsOnlineAt(now)
                   || previous.State != state
                   || previous.Problem != problem;
        }

        public SensorLiveStatus? Get(long sensorId) => _entries.GetValueOrDefault(sensorId);

        public void RequestEmptyBoard(long sensorId) => _emptyBoard[sensorId] = (Guid.NewGuid(), _time.GetUtcNow().UtcDateTime);

        public Guid? GetEmptyBoardRequest(long sensorId)
            => _emptyBoard.TryGetValue(sensorId, out var request)
               && _time.GetUtcNow().UtcDateTime - request.At < SensorRules.EmptyBoardRequestLifetime
                ? request.Id
                : null;

        public void Remove(long sensorId)
        {
            _entries.TryRemove(sensorId, out _);
            _emptyBoard.TryRemove(sensorId, out _);
        }
    }
}
