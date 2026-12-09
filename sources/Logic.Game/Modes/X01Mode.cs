using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Game;
using Shared.Enums;

namespace Logic.Game.Modes
{
    /// <summary>
    /// X01 (301/501/701). Bust: Rest &lt; 0; bei Double-Out zusätzlich Rest = 1 oder Rest = 0 ohne Double/Bullseye.
    /// Bei Bust wird die ganze Aufnahme verworfen.
    /// </summary>
    public sealed class X01Mode : IGameMode
    {
        private readonly X01Settings _settings;

        public X01Mode(X01Settings settings)
        {
            _settings = settings;
        }

        public GameSettings Settings => _settings;

        public LegState CreateLeg(IReadOnlyList<ParticipantInfo> participants)
            => new X01LegState(participants.Count, _settings.StartScore);

        public void BeginTurn(LegState leg, int participantIndex)
        {
            var state = (X01LegState)leg;
            state.MarkTurnStart(participantIndex);
        }

        public DartOutcome ApplyDart(LegState leg, int participantIndex, Dart dart)
        {
            var state = (X01LegState)leg;
            var after = state.GetRemaining(participantIndex) - dart.Score;

            var isBust = after < 0
                         || (_settings.OutMode == X01OutModeEnum.Double && (after == 1 || (after == 0 && !dart.IsDouble)));

            if (isBust)
            {
                state.RevertTurn(participantIndex);
                return new DartOutcome(0, IsBust: true, IsLegWon: false);
            }

            state.SetRemaining(participantIndex, after);
            return new DartOutcome(dart.Score, IsBust: false, IsLegWon: after == 0);
        }

        public int GetLegWinner(LegState leg, IReadOnlyList<ParticipantInfo> participants)
            => throw new InvalidOperationException("X01-Legs enden nur durch Checkout.");

        public IReadOnlyList<CheckoutRoute> GetSuggestions(LegState leg, int participantIndex, int dartsLeft)
            => CheckoutCalculator.GetRoutes(((X01LegState)leg).GetRemaining(participantIndex), dartsLeft, _settings.OutMode);
    }
}
