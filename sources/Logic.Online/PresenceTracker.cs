using System.Collections.Concurrent;
using Shared.Interfaces.Services;

namespace Logic.Online
{
    /// <summary>Anwesenheit im Speicher (Singleton). Threadsicher über einen Lock je Benutzer-Eintrag.</summary>
    public sealed class PresenceTracker : IPresenceTracker
    {
        private sealed class Entry
        {
            public readonly HashSet<string> Connections = [];
            public DateTime? OfflineSince;
        }

        private readonly ConcurrentDictionary<long, Entry> _entries = new();
        private readonly TimeProvider _time;
        private readonly DateTime _startedAt;

        public PresenceTracker(TimeProvider time)
        {
            _time = time;
            _startedAt = Now;
        }

        private DateTime Now => _time.GetUtcNow().UtcDateTime;

        public bool Connect(long userId, string connectionId)
        {
            var entry = _entries.GetOrAdd(userId, _ => new Entry());
            lock (entry)
            {
                var wasOffline = entry.Connections.Count == 0;
                entry.Connections.Add(connectionId);
                entry.OfflineSince = null;
                return wasOffline;
            }
        }

        public bool Disconnect(long userId, string connectionId)
        {
            if (!_entries.TryGetValue(userId, out var entry))
            {
                return false;
            }

            lock (entry)
            {
                if (!entry.Connections.Remove(connectionId) || entry.Connections.Count > 0)
                {
                    return false;
                }

                entry.OfflineSince = Now;
                return true;
            }
        }

        public bool IsOnline(long userId) => OfflineSince(userId) == null;

        public DateTime? OfflineSince(long userId)
        {
            if (!_entries.TryGetValue(userId, out var entry))
            {
                return _startedAt;
            }

            lock (entry)
            {
                return entry.Connections.Count > 0 ? null : entry.OfflineSince ?? _startedAt;
            }
        }
    }
}
