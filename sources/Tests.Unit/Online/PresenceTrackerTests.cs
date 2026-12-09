using Logic.Online;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Online
{
    public class PresenceTrackerTests
    {
        private static readonly DateTimeOffset Start = new(2026, 12, 9, 21, 0, 0, TimeSpan.Zero);
        private readonly FixedTimeProvider _time = new(Start);

        [Fact]
        public void UnknownUser_CountsAsOfflineSinceStart()
        {
            var sut = new PresenceTracker(_time);

            Assert.False(sut.IsOnline(1));
            Assert.Equal(Start.UtcDateTime, sut.OfflineSince(1));
        }

        [Fact]
        public void MultipleConnections_OfflineOnlyAfterLastOneCloses()
        {
            var sut = new PresenceTracker(_time);

            Assert.True(sut.Connect(1, "a"));
            Assert.False(sut.Connect(1, "b"));
            Assert.False(sut.Disconnect(1, "a"));
            Assert.True(sut.IsOnline(1));

            _time.Now = Start.AddMinutes(3);
            Assert.True(sut.Disconnect(1, "b"));
            Assert.Equal(Start.AddMinutes(3).UtcDateTime, sut.OfflineSince(1));

            Assert.True(sut.Connect(1, "c"));
            Assert.Null(sut.OfflineSince(1));
        }
    }
}
