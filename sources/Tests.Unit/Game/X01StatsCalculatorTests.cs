using Logic.Game.Stats;
using Shared.Enums;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class X01StatsCalculatorTests
    {
        private readonly X01StatsCalculator _sut = new();

        [Fact]
        public void OpenLeg_HasNoStats()
        {
            var game = X01();
            game.Throws("T20 T20 T20");

            Assert.Empty(_sut.Calculate(game.State));
        }

        [Fact]
        public void FinishedLeg_CalculatesWinnerAndLoser()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20");      // Alice 121 (180)
            game.Throws("Miss Miss Miss");   // Bob
            game.Throws("T20 T7 D20");       // Alice: 60 + 21 + 40 = 121 -> Check-out

            var stats = _sut.Calculate(game.State);
            var alice = stats.Single(s => s.ParticipantId == Alice);
            var bob = stats.Single(s => s.ParticipantId == Bob);

            Assert.True(alice.Won);
            Assert.Equal(6, alice.DartsThrown);
            Assert.Equal(301, alice.PointsScored);
            Assert.Equal(150.5m, alice.ThreeDartAverage);
            Assert.Equal(6, alice.First9Darts);
            Assert.Equal(301, alice.First9Points);
            Assert.Equal(1, alice.CheckoutAttempts);   // nur bei Rest 40
            Assert.Equal(1, alice.CheckoutHits);
            Assert.Equal(121, alice.CheckoutScore);
            Assert.Equal(1, alice.Count180);
            Assert.Equal(1, alice.Count100Plus);       // 121

            Assert.False(bob.Won);
            Assert.Equal(3, bob.DartsThrown);
            Assert.Equal(0, bob.PointsScored);
            Assert.Null(bob.CheckoutScore);
        }

        [Fact]
        public void CheckoutAttempts_CountEveryDartOnAOneDartFinish()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20");      // 121
            game.Throws("Miss Miss Miss");
            game.Throws("T20 S1 S20");       // 61 -> 60 -> 40 (keine Aufnahme > 100)
            game.Throws("Miss Miss Miss");
            game.Throws("S20 D10");          // 40 -> 20 -> D10 = 0 gewonnen

            var alice = _sut.Calculate(game.State).Single(s => s.ParticipantId == Alice);

            Assert.True(alice.Won);
            Assert.Equal(8, alice.DartsThrown);
            Assert.Equal(301, alice.PointsScored);
            Assert.Equal(40, alice.CheckoutScore);
            // Versuche: Rest 40 (Dart 1 der 3. Aufnahme) und Rest 20 (Dart 2) = 2; davor keine Ein-Dart-Finishs.
            Assert.Equal(2, alice.CheckoutAttempts);
        }

        [Fact]
        public void BustTurn_CountsDarts_ButNoPoints()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20");      // 121
            game.Throws("Miss Miss Miss");
            game.Throws("T20 T20");          // 61 -> 1 -> Bust (2 Darts)
            game.Throws("Miss Miss Miss");
            game.Throws("T20 T7 D20");       // 121 -> 0

            var alice = _sut.Calculate(game.State).Single(s => s.ParticipantId == Alice);

            Assert.Equal(8, alice.DartsThrown);
            Assert.Equal(301, alice.PointsScored);
            Assert.Equal(1, alice.Count180);
        }

        [Fact]
        public void ScoreBuckets_AreExclusive()
        {
            var game = X01(startScore: 701);
            game.Throws("T20 T20 T20");      // 180
            game.Throws("Miss Miss Miss");
            game.Throws("T20 T20 S20");      // 140
            game.Throws("Miss Miss Miss");
            game.Throws("T20 S20 S20");      // 100
            game.Throws("Miss Miss Miss");
            game.Throws("T20 T20 T20");      // 180 -> 101
            game.Throws("Miss Miss Miss");
            game.Throws("T19 S4 D20");       // 57 + 4 + 40 = 101 -> gewonnen

            var alice = _sut.Calculate(game.State).Single(s => s.ParticipantId == Alice);

            Assert.Equal(2, alice.Count180);
            Assert.Equal(1, alice.Count140Plus);
            Assert.Equal(2, alice.Count100Plus);     // 100 und 101
            Assert.Equal(9, alice.First9Darts);
            Assert.Equal(420, alice.First9Points);
        }

        [Fact]
        public void StraightOut_CheckoutAttempts_UseSingleDartFinishes()
        {
            var game = X01(startScore: 301, outMode: X01OutModeEnum.Straight);
            game.Throws("T20 T20 T20 Miss Miss Miss T20 T20 S1");

            var alice = _sut.Calculate(game.State).Single(s => s.ParticipantId == Alice);

            Assert.Equal(1, alice.CheckoutAttempts);   // nur bei Rest 1
            Assert.Equal(1, alice.CheckoutHits);
        }
    }
}
