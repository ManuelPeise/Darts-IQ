using Shared.Enums;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class X01RulesTests
    {
        [Fact]
        public void Scores_AreSubtracted()
        {
            var game = X01();

            game.Throws("T20 T20 T20");

            Assert.Equal(321, game.Remaining(Alice));
            Assert.Equal(Bob, game.State.CurrentParticipantId);
            Assert.Equal(180, game.State.Legs[0].Turns[0].Points);
        }

        [Fact]
        public void Bust_RemainingOne_RevertsWholeTurnAndEndsIt()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20");      // Alice 121
            game.Throws("Miss Miss Miss");   // Bob
            game.Throws("T20");              // Alice 61

            game.Throws("T20");              // 1 -> Bust (Double-Out)

            Assert.Equal(121, game.Remaining(Alice));
            Assert.Equal(Bob, game.State.CurrentParticipantId);
            var turn = game.State.Legs[0].Turns[^1];
            Assert.True(turn.IsBust);
            Assert.True(turn.IsComplete);
            Assert.Equal(0, turn.Points);
        }

        [Fact]
        public void Bust_BelowZero_RevertsWholeTurn()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20");       // Alice 121
            game.Throws("Miss Miss Miss");
            game.Throws("T19 T20 T20");       // 121 - 57 - 60 = 4, dann -60 -> unter 0 -> Bust

            Assert.Equal(121, game.Remaining(Alice));
            Assert.True(game.State.Legs[0].Turns[^1].IsBust);
        }

        [Fact]
        public void DoubleOut_FinishWithDouble_WinsLeg()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20");       // Alice 121
            game.Throws("Miss Miss Miss");
            game.Throws("T20 T7 D20");        // 121 - 60 - 21 - 40 = 0

            Assert.Equal(Alice, game.State.Legs[0].WinnerParticipantId);
            Assert.Equal(1, game.State.LegsWon[Alice]);
        }

        [Fact]
        public void DoubleOut_ZeroWithSingle_IsBust()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20");       // 121
            game.Throws("Miss Miss Miss");
            game.Throws("T20 S1 T20");        // 121 - 60 - 1 = 60, dann T20 -> 0 ohne Double -> Bust

            Assert.Equal(121, game.Remaining(Alice));
            Assert.Null(game.State.Legs[0].WinnerParticipantId);
        }

        [Fact]
        public void DoubleOut_Bullseye_Finishes()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20");       // 121
            game.Throws("Miss Miss Miss");
            game.Throws("T20 S11 Bull");      // 121 - 60 - 11 - 50 = 0

            Assert.Equal(Alice, game.State.Legs[0].WinnerParticipantId);
        }

        [Fact]
        public void StraightOut_FinishWithSingle_WinsLeg()
        {
            var game = X01(startScore: 301, outMode: X01OutModeEnum.Straight);
            game.Throws("T20 T20 T20");       // 121
            game.Throws("Miss Miss Miss");
            game.Throws("T20 T20 S1");        // 0

            Assert.Equal(Alice, game.State.Legs[0].WinnerParticipantId);
        }

        [Fact]
        public void StraightOut_RemainingOne_IsAllowed()
        {
            var game = X01(startScore: 301, outMode: X01OutModeEnum.Straight);
            game.Throws("T20 T20 T20 Miss Miss Miss T20 T20");

            Assert.Equal(1, game.Remaining(Alice));
        }
    }
}
