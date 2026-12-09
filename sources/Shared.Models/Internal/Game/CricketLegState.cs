namespace Shared.Models.Internal.Game
{
    /// <summary>Cricket: Marks (0–3) je Ziel und Punkte je Teilnehmer.</summary>
    public sealed class CricketLegState : LegState
    {
        public const int MarksToClose = 3;

        /// <summary>Ziele in Spielreihenfolge: 20 … 15, Bull (25).</summary>
        public static readonly IReadOnlyList<int> Targets = [20, 19, 18, 17, 16, 15, Dart.BullSegment];

        private readonly int[,] _marks;
        private readonly int[] _points;

        public CricketLegState(int participantCount)
        {
            _marks = new int[participantCount, Targets.Count];
            _points = new int[participantCount];
        }

        public int ParticipantCount => _points.Length;

        public static bool IsTarget(int segment) => Targets.Contains(segment);

        public int GetMarks(int participantIndex, int target) => _marks[participantIndex, IndexOf(target)];

        public bool IsClosed(int participantIndex, int target) => GetMarks(participantIndex, target) >= MarksToClose;

        public bool HasClosedAll(int participantIndex) => Targets.All(t => IsClosed(participantIndex, t));

        public int GetPoints(int participantIndex) => _points[participantIndex];

        public void AddMarks(int participantIndex, int target, int marks)
        {
            var i = IndexOf(target);
            _marks[participantIndex, i] = Math.Min(MarksToClose, _marks[participantIndex, i] + marks);
        }

        public void AddPoints(int participantIndex, int points) => _points[participantIndex] += points;

        private static int IndexOf(int target)
        {
            for (var i = 0; i < Targets.Count; i++)
            {
                if (Targets[i] == target)
                {
                    return i;
                }
            }

            throw new ArgumentOutOfRangeException(nameof(target), target, "Kein Cricket-Ziel.");
        }
    }
}
