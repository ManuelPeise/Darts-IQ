namespace Shared.Models.Internal.Game
{
    /// <summary>Around the Clock: aktuelles Ziel je Teilnehmer (1 … 20, dann Bull).</summary>
    public sealed class AroundTheClockLegState : LegState
    {
        /// <summary>1 … 20, danach Bull.</summary>
        public static readonly IReadOnlyList<int> Targets = [.. Enumerable.Range(1, 20), Dart.BullSegment];

        private readonly int[] _targetIndex;

        public AroundTheClockLegState(int participantCount)
        {
            _targetIndex = new int[participantCount];
        }

        public int GetTarget(int participantIndex) => Targets[Math.Min(_targetIndex[participantIndex], Targets.Count - 1)];

        /// <summary>Anzahl bereits getroffener Ziele.</summary>
        public int GetProgress(int participantIndex) => _targetIndex[participantIndex];

        public void Advance(int participantIndex) => _targetIndex[participantIndex]++;
    }
}
