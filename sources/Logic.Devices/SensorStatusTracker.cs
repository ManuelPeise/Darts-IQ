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

        public void Remove(long sensorId) => _entries.TryRemove(sensorId, out _);
    }
}
