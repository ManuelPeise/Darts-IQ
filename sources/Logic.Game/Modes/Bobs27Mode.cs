using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Game;

namespace Logic.Game.Modes
{
    /// <summary>
    /// Bob's 27: Start mit 27, je 3 Darts auf D1 … D20, dann Bullseye. Jeder Treffer + Wert des Doubles,
    /// kein Treffer in der Aufnahme − Wert des Doubles. Unter 0 ist der Spieler fertig.
    /// Gewinner: wer alle Ziele geschafft hat, dann höchster Stand (bei Gleichstand der Erste in der Reihenfolge).
    /// </summary>
    public sealed class Bobs27Mode : IGameMode
    {
        private const int DartsPerTarget = 3;

        private readonly Bobs27Settings _settings;

        public Bobs27Mode(Bobs27Settings settings)
        {
            _settings = settings;
        }

        public GameSettings Settings => _settings;

        public LegState CreateLeg(IReadOnlyList<ParticipantInfo> participants) => new Bobs27LegState(participants.Count);

        public void BeginTurn(LegState leg, int participantIndex) => ((Bobs27LegState)leg).BeginTurn(participantIndex);

        public DartOutcome ApplyDart(LegState leg, int participantIndex, Dart dart)
        {
            var state = (Bobs27LegState)leg;
            var target = state.GetTarget(participantIndex);
            var hit = dart == target;

            state.RegisterDart(participantIndex, hit);
            var points = hit ? target.Score : 0;
            state.AddScore(participantIndex, points);

            if (state.DartsThisTurn(participantIndex) < DartsPerTarget)
            {
                return new DartOutcome(points, IsBust: false, IsLegWon: false);
            }

            // Aufnahme auf dieses Double beendet.
            if (state.HitsThisTurn(participantIndex) == 0)
            {
                points -= target.Score;
                state.AddScore(participantIndex, -target.Score);
            }

            state.Advance(participantIndex);
            var finished = state.IsBelowZero(participantIndex) || state.HasCompletedAllTargets(participantIndex);

            return new DartOutcome(points, IsBust: false, IsLegWon: false, IsParticipantFinished: finished);
        }

        public int GetLegWinner(LegState leg, IReadOnlyList<ParticipantInfo> participants)
        {
            var state = (Bobs27LegState)leg;

            return Enumerable.Range(0, participants.Count)
                .OrderByDescending(i => state.HasCompletedAllTargets(i))
                .ThenByDescending(i => state.GetScore(i))
                .ThenByDescending(i => state.GetProgress(i))
                .ThenBy(i => i)
                .First();
        }

        public IReadOnlyList<CheckoutRoute> GetSuggestions(LegState leg, int participantIndex, int dartsLeft) => [];
    }
}
