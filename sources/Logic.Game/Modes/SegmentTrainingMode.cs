using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Game;

namespace Logic.Game.Modes
{
    /// <summary>
    /// Segment-Training: feste Anzahl Darts auf ein Zielfeld; Treffer = exakt dieses Feld.
    /// Gewinner bei mehreren Spielern: meiste Treffer (bei Gleichstand der Erste in der Reihenfolge).
    /// </summary>
    public sealed class SegmentTrainingMode : IGameMode
    {
        private readonly SegmentTrainingSettings _settings;

        public SegmentTrainingMode(SegmentTrainingSettings settings)
        {
            _settings = settings;
        }

        public GameSettings Settings => _settings;

        public LegState CreateLeg(IReadOnlyList<ParticipantInfo> participants)
            => new SegmentTrainingLegState(participants.Count, _settings.Target, _settings.DartCount);

        public void BeginTurn(LegState leg, int participantIndex)
        {
        }

        public DartOutcome ApplyDart(LegState leg, int participantIndex, Dart dart)
        {
            var state = (SegmentTrainingLegState)leg;
            var hit = dart == state.Target;

            state.Register(participantIndex, hit);

            return new DartOutcome(
                hit ? 1 : 0,
                IsBust: false,
                IsLegWon: false,
                IsParticipantFinished: state.GetDartsRemaining(participantIndex) == 0);
        }

        public int GetLegWinner(LegState leg, IReadOnlyList<ParticipantInfo> participants)
        {
            var state = (SegmentTrainingLegState)leg;

            return Enumerable.Range(0, participants.Count)
                .OrderByDescending(state.GetHits)
                .ThenBy(i => i)
                .First();
        }

        public IReadOnlyList<CheckoutRoute> GetSuggestions(LegState leg, int participantIndex, int dartsLeft) => [];
    }
}
