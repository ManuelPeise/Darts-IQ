namespace Shared.Models.Internal.Game
{
    /// <summary>Segment-Training: Treffer und geworfene Darts je Teilnehmer.</summary>
    public sealed class SegmentTrainingLegState : LegState
    {
        private readonly int[] _hits;
        private readonly int[] _darts;

        public SegmentTrainingLegState(int participantCount, Dart target, int dartCount)
        {
            Target = target;
            DartCount = dartCount;
            _hits = new int[participantCount];
            _darts = new int[participantCount];
        }

        public Dart Target { get; }
        public int DartCount { get; }

        public int GetHits(int participantIndex) => _hits[participantIndex];
        public int GetDartsThrown(int participantIndex) => _darts[participantIndex];
        public int GetDartsRemaining(int participantIndex) => DartCount - _darts[participantIndex];

        public decimal GetHitRate(int participantIndex)
            => _darts[participantIndex] == 0 ? 0 : Math.Round(_hits[participantIndex] * 100m / _darts[participantIndex], 1);

        public void Register(int participantIndex, bool hit)
        {
            _darts[participantIndex]++;
            if (hit)
            {
                _hits[participantIndex]++;
            }
        }
    }
}
