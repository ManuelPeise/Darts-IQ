using Shared.Models.Internal.Game;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class AroundTheClockModeTests
    {
        private static GameDriver Clock(int players = 2) => new(new AroundTheClockSettings(), players);

        private static AroundTheClockLegState Leg(GameDriver game) => (AroundTheClockLegState)game.State.CurrentLeg;

        [Fact]
        public void AnyMultiplierOfCurrentTarget_Advances()
        {
            var game = Clock();

            game.Throws("S1 D2 T3");

            Assert.Equal(4, Leg(game).GetTarget(0));
            Assert.Equal(3, Leg(game).GetProgress(0));
        }

        [Fact]
        public void WrongSegment_DoesNotAdvance()
        {
            var game = Clock();

            game.Throws("S2 S20 Miss");

            Assert.Equal(1, Leg(game).GetTarget(0));
        }

        [Fact]
        public void HittingBull_AfterTwenty_WinsGame()
        {
            var game = Clock(players: 1);
            var darts = string.Join(" ", Enumerable.Range(1, 20).Select(i => $"S{i}")) + " 25";

            game.Throws(darts);

            Assert.True(game.State.IsFinished);
            Assert.Equal(Alice, game.State.WinnerParticipantId);
        }

        [Fact]
        public void TrainingModes_HaveExactlyOneLeg()
        {
            Assert.NotEmpty(new AroundTheClockSettings { LegsToWin = 3 }.Validate());
            Assert.Empty(new AroundTheClockSettings().Validate());
        }
    }
}
