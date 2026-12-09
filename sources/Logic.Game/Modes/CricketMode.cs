using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Game;

namespace Logic.Game.Modes
{
    /// <summary>
    /// Cricket (Standard): 15–20 und Bull schließen (3 Marks). Weitere Treffer auf ein eigenes geschlossenes Ziel
    /// bringen Punkte, solange mindestens ein Gegner es noch offen hat. Gewonnen: alles zu und Punkte ≥ jeder Gegner.
    /// </summary>
    public sealed class CricketMode : IGameMode
    {
        private readonly CricketSettings _settings;

        public CricketMode(CricketSettings settings)
        {
            _settings = settings;
        }

        public GameSettings Settings => _settings;

        public LegState CreateLeg(IReadOnlyList<ParticipantInfo> participants) => new CricketLegState(participants.Count);

        public void BeginTurn(LegState leg, int participantIndex)
        {
        }

        public DartOutcome ApplyDart(LegState leg, int participantIndex, Dart dart)
        {
            var state = (CricketLegState)leg;

            if (dart.IsMiss || !CricketLegState.IsTarget(dart.Segment))
            {
                return new DartOutcome(0, IsBust: false, IsLegWon: false);
            }

            var target = dart.Segment;
            var marks = dart.Multiplier;                // Outer Bull = 1, Bullseye = 2
            var missing = CricketLegState.MarksToClose - state.GetMarks(participantIndex, target);
            var closing = Math.Min(marks, Math.Max(0, missing));
            var extra = marks - closing;

            state.AddMarks(participantIndex, target, closing);

            var points = 0;
            if (extra > 0 && AnyOpponentOpen(state, participantIndex, target))
            {
                points = extra * target;
                state.AddPoints(participantIndex, points);
            }

            return new DartOutcome(points, IsBust: false, IsLegWon: HasWon(state, participantIndex));
        }

        public int GetLegWinner(LegState leg, IReadOnlyList<ParticipantInfo> participants)
            => throw new InvalidOperationException("Cricket-Legs enden nur durch Schließen aller Ziele.");

        public IReadOnlyList<CheckoutRoute> GetSuggestions(LegState leg, int participantIndex, int dartsLeft) => [];

        private static bool AnyOpponentOpen(CricketLegState state, int participantIndex, int target)
            => Enumerable.Range(0, state.ParticipantCount).Any(i => i != participantIndex && !state.IsClosed(i, target));

        private static bool HasWon(CricketLegState state, int participantIndex)
            => state.HasClosedAll(participantIndex)
               && Enumerable.Range(0, state.ParticipantCount)
                   .Where(i => i != participantIndex)
                   .All(i => state.GetPoints(participantIndex) >= state.GetPoints(i));
    }
}
