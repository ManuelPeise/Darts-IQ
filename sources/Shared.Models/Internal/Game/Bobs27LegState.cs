namespace Shared.Models.Internal.Game
{
    /// <summary>Bob's 27: Punktestand und aktuelles Double je Teilnehmer.</summary>
    public sealed class Bobs27LegState : LegState
    {
        public const int StartScore = 27;

        /// <summary>D1 … D20, dann Bullseye.</summary>
        public static readonly IReadOnlyList<Dart> Targets = [.. Enumerable.Range(1, 20).Select(Dart.D), Dart.Bullseye];

        private readonly int[] _score;
        private readonly int[] _targetIndex;
        private readonly int[] _hitsThisTurn;
        private readonly int[] _dartsThisTurn;

        public Bobs27LegState(int participantCount)
        {
            _score = Enumerable.Repeat(StartScore, participantCount).ToArray();
            _targetIndex = new int[participantCount];
            _hitsThisTurn = new int[participantCount];
            _dartsThisTurn = new int[participantCount];
        }

        public int GetScore(int participantIndex) => _score[participantIndex];

        /// <summary>Aktuelles Ziel; nach dem Bull bleibt es beim Bull.</summary>
        public Dart GetTarget(int participantIndex) => Targets[Math.Min(_targetIndex[participantIndex], Targets.Count - 1)];

        /// <summary>Anzahl abgeschlossener Ziele.</summary>
        public int GetProgress(int participantIndex) => _targetIndex[participantIndex];

        /// <summary>Alle Ziele inkl. Bull gespielt (nicht vorzeitig unter 0 gefallen).</summary>
        public bool HasCompletedAllTargets(int participantIndex) => _targetIndex[participantIndex] >= Targets.Count;

        public bool IsBelowZero(int participantIndex) => _score[participantIndex] < 0;

        public int HitsThisTurn(int participantIndex) => _hitsThisTurn[participantIndex];
        public int DartsThisTurn(int participantIndex) => _dartsThisTurn[participantIndex];

        public void BeginTurn(int participantIndex)
        {
            _hitsThisTurn[participantIndex] = 0;
            _dartsThisTurn[participantIndex] = 0;
        }

        public void RegisterDart(int participantIndex, bool hit)
        {
            _dartsThisTurn[participantIndex]++;
            if (hit)
            {
                _hitsThisTurn[participantIndex]++;
            }
        }

        public void AddScore(int participantIndex, int delta) => _score[participantIndex] += delta;

        public void Advance(int participantIndex) => _targetIndex[participantIndex]++;
    }
}
