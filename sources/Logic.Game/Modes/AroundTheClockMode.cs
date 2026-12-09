using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Game;

namespace Logic.Game.Modes
{
    /// <summary>
    /// Around the Clock: 1 → 20 → Bull der Reihe nach. Single, Double und Triple des aktuellen Ziels zählen gleich;
    /// für Bull zählen Outer Bull und Bullseye. Gewonnen, wer zuerst Bull trifft.
    /// </summary>
    public sealed class AroundTheClockMode : IGameMode
    {
        private readonly AroundTheClockSettings _settings;

        public AroundTheClockMode(AroundTheClockSettings settings)
        {
            _settings = settings;
        }

        public GameSettings Settings => _settings;

        public LegState CreateLeg(IReadOnlyList<ParticipantInfo> participants) => new AroundTheClockLegState(participants.Count);

        public void BeginTurn(LegState leg, int participantIndex)
        {
        }

        public DartOutcome ApplyDart(LegState leg, int participantIndex, Dart dart)
        {
            var state = (AroundTheClockLegState)leg;
            var target = state.GetTarget(participantIndex);

            if (dart.IsMiss || dart.Segment != target)
            {
                return new DartOutcome(0, IsBust: false, IsLegWon: false);
            }

            state.Advance(participantIndex);
            return new DartOutcome(1, IsBust: false, IsLegWon: target == Dart.BullSegment);
        }

        public int GetLegWinner(LegState leg, IReadOnlyList<ParticipantInfo> participants)
            => throw new InvalidOperationException("Around the Clock endet, sobald jemand Bull trifft.");

        public IReadOnlyList<CheckoutRoute> GetSuggestions(LegState leg, int participantIndex, int dartsLeft) => [];
    }
}
