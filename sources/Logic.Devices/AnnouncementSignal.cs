using System.Collections.Concurrent;
using Shared.Interfaces.Services;

namespace Logic.Devices
{
    /// <summary>Weckrufe je Board im Speicher (Singleton).</summary>
    public sealed class AnnouncementSignal : IAnnouncementSignal
    {
        private readonly ConcurrentDictionary<long, TaskCompletionSource> _waiting = new();

        private static TaskCompletionSource Create() => new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Next(long deviceId) => _waiting.GetOrAdd(deviceId, _ => Create()).Task;

        public void Pulse(long deviceId)
        {
            if (_waiting.TryRemove(deviceId, out var waiting))
            {
                waiting.TrySetResult();
            }
        }
    }
}
