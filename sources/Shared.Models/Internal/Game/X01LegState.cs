namespace Shared.Models.Internal.Game
{
    /// <summary>Stand eines X01-Legs: Restpunkte je Teilnehmer (Index = Wurfreihenfolge).</summary>
    public sealed class X01LegState : LegState
    {
        private readonly int[] _remaining;
        private readonly int[] _remainingAtTurnStart;

        public X01LegState(int participantCount, int startScore)
        {
            _remaining = Enumerable.Repeat(startScore, participantCount).ToArray();
            _remainingAtTurnStart = (int[])_remaining.Clone();
        }

        public IReadOnlyList<int> RemainingScores => _remaining;

        public int GetRemaining(int participantIndex) => _remaining[participantIndex];

        public void SetRemaining(int participantIndex, int remaining) => _remaining[participantIndex] = remaining;

        /// <summary>Merkt den Stand zu Beginn einer Aufnahme (für Bust).</summary>
        public void MarkTurnStart(int participantIndex) => _remainingAtTurnStart[participantIndex] = _remaining[participantIndex];

        /// <summary>Stellt den Stand vom Beginn der Aufnahme wieder her (Bust).</summary>
        public void RevertTurn(int participantIndex) => _remaining[participantIndex] = _remainingAtTurnStart[participantIndex];
    }
}
