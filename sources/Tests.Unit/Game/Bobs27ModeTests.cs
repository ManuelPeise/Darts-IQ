using Shared.Models.Internal.Game;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class Bobs27ModeTests
    {
        private static GameDriver Bobs(int players = 2) => new(new Bobs27Settings(), players);

        private static Bobs27LegState Leg(GameDriver game) => (Bobs27LegState)game.State.CurrentLeg;

        [Fact]
        public void Hits_AddDoubleValue_AndAdvanceAfterThreeDarts()
        {
            var game = Bobs();

            game.Throws("D1 D1 Miss");

            Assert.Equal(27 + 2 + 2, Leg(game).GetScore(0));
            Assert.Equal(Dart.D(2), Leg(game).GetTarget(0));
        }

        [Fact]
        public void NoHitInTurn_SubtractsDoubleValue()
        {
            var game = Bobs();

            game.Throws("S1 Miss T1");       // keine D1-Treffer

            Assert.Equal(25, Leg(game).GetScore(0));
        }

        [Fact]
        public void BelowZero_PlayerIsFinished_AndSkipped_BestScoreWins()
        {
            var game = Bobs();

            // Alice verfehlt alles: 27 -2 -4 -6 -8 -10 = -3 nach 5 Aufnahmen.
            // Bob trifft einmal D1 und verfehlt dann: 29 -4 -6 -8 -10 -12 = -11 nach 6 Aufnahmen.
            game.Throws("Miss Miss Miss");   // A D1
            game.Throws("D1 Miss Miss");     // B D1
            for (var i = 0; i < 4; i++)
            {
                game.Throws("Miss Miss Miss");   // A
                game.Throws("Miss Miss Miss");   // B
            }

            Assert.Contains(Alice, game.State.FinishedInCurrentLeg);
            Assert.Equal(-3, Leg(game).GetScore(0));
            Assert.Equal(Bob, game.State.CurrentParticipantId);   // Alice wird übersprungen

            game.Throws("Miss Miss Miss");   // Bob D6 -> -11 -> fertig

            Assert.True(game.State.IsFinished);
            Assert.Equal(Alice, game.State.WinnerParticipantId); // -3 > -11
        }

        [Fact]
        public void CompletingAllTargets_FinishesWithFinalScore()
        {
            var game = Bobs(players: 1);

            for (var d = 1; d <= 20; d++)
            {
                game.Throws($"D{d} Miss Miss");
            }

            game.Throws("Bull Miss Miss");

            Assert.True(game.State.IsFinished);
            Assert.Equal(27 + 420 + 50, Leg(game).GetScore(0));
            Assert.True(Leg(game).HasCompletedAllTargets(0));
        }
    }
}
