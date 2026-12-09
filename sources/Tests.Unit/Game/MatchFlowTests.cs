using Shared.Enums;
using Shared.Models.Internal.Game;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class MatchFlowTests
    {
        /// <summary>Spieler am Zug gewinnt ein 301-Straight-Out-Leg in 2 Aufnahmen; Gegner wirft daneben.</summary>
        private static void CurrentStarterWinsLeg(GameDriver game)
        {
            game.Throws("T20 T20 T20");      // Starter 121
            game.Throws("Miss Miss Miss");   // Gegner
            game.Throws("T20 T20 S1");       // Starter 0
        }

        [Fact]
        public void TurnEndsAfterThreeDarts_AndRotates()
        {
            var game = X01(players: 3);

            game.Throws("S1 S1");
            Assert.Equal(Alice, game.State.CurrentParticipantId);
            Assert.Equal(2, game.State.DartsInCurrentTurn);

            game.Throws("S1");
            Assert.Equal(Bob, game.State.CurrentParticipantId);
            Assert.Equal(0, game.State.DartsInCurrentTurn);

            game.Throws("S1 S1 S1");
            Assert.Equal(3, game.State.CurrentParticipantId);
        }

        [Fact]
        public void StartingParticipant_IsRespected()
        {
            var game = X01(startingIndex: 1);

            Assert.Equal(Bob, game.State.CurrentParticipantId);
            Assert.Equal(Bob, game.State.Legs[0].StarterParticipantId);
        }

        [Fact]
        public void NewLeg_ResetsScores_AndStarterAlternates()
        {
            var game = X01(startScore: 301, outMode: X01OutModeEnum.Straight);

            CurrentStarterWinsLeg(game);   // Leg 1: Alice beginnt und gewinnt

            Assert.Equal(2, game.State.CurrentLegNumber);
            Assert.Equal(Bob, game.State.Legs[1].StarterParticipantId);
            Assert.Equal(Bob, game.State.CurrentParticipantId);
            Assert.Equal(301, game.Remaining(Alice));
            Assert.Equal(301, game.Remaining(Bob));
        }

        [Theory]
        [InlineData(3)]
        [InlineData(5)]
        public void FirstToX_FinishesMatch(int legsToWin)
        {
            var game = X01(startScore: 301, outMode: X01OutModeEnum.Straight, legsToWin: legsToWin);

            // Jeder Starter gewinnt sein Leg -> Alice gewinnt Legs 1,3,5,…, Bob 2,4,…
            while (!game.State.IsFinished)
            {
                CurrentStarterWinsLeg(game);
            }

            Assert.Equal(Alice, game.State.WinnerParticipantId);
            Assert.Equal(legsToWin, game.State.LegsWon[Alice]);
            Assert.Equal(legsToWin - 1, game.State.LegsWon[Bob]);
            Assert.Equal(2 * legsToWin - 1, game.State.Legs.Count);
            Assert.Null(game.State.CurrentParticipantId);
        }

        [Fact]
        public void ThrowAfterMatchEnd_IsRejected()
        {
            var game = X01(startScore: 301, outMode: X01OutModeEnum.Straight);
            while (!game.State.IsFinished)
            {
                CurrentStarterWinsLeg(game);
            }

            var result = game.Throw(Dart.T(20), participantId: Alice);

            Assert.Equal(ThrowStatusEnum.Rejected, result.Status);
            Assert.Equal(ThrowRejectReasonEnum.GameFinished, result.RejectReason);
        }

        [Fact]
        public void InvalidSettings_AreRejected()
        {
            Assert.Throws<ArgumentException>(() => X01(startScore: 401));
            Assert.Throws<ArgumentException>(() => X01(legsToWin: 4));
        }
    }
}
