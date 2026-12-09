using Logic.Game.Bots;
using Shared.Models.Internal.Game;
using Tests.Unit.TestHelpers;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class SimpleBotTests
    {
        private static double HitRate(int level, Dart target, int throws = 20000, int seed = 42)
        {
            var bot = new SimpleBot(new SeededRandomProvider(seed));
            return Enumerable.Range(0, throws).Count(_ => bot.Throw(target, level) == target) / (double)throws;
        }

        [Fact]
        public void HitRates_IncreaseWithLevel()
        {
            var rates = Enumerable.Range(1, 5).Select(level => HitRate(level, Dart.T(20))).ToList();

            for (var i = 1; i < rates.Count; i++)
            {
                Assert.True(rates[i] > rates[i - 1], $"Stufe {i + 1}: {rates[i]} <= {rates[i - 1]}");
            }

            Assert.InRange(rates[4], 0.35, 0.45);   // Stufe 5: 40 % auf T20
        }

        [Fact]
        public void Throws_AreAlwaysValid()
        {
            var bot = new SimpleBot(new SeededRandomProvider(7));
            var targets = new[] { Dart.T(20), Dart.D(16), Dart.S(5), Dart.Bullseye, Dart.OuterBull, Dart.D(1), Dart.T(5) };

            foreach (var level in Enumerable.Range(1, 5))
            {
                foreach (var target in targets)
                {
                    for (var i = 0; i < 500; i++)
                    {
                        Assert.True(bot.Throw(target, level).IsValid);
                    }
                }
            }
        }

        [Fact]
        public void SameSeed_IsReproducible()
        {
            var a = new SimpleBot(new SeededRandomProvider(99));
            var b = new SimpleBot(new SeededRandomProvider(99));

            var seqA = Enumerable.Range(0, 50).Select(_ => a.Throw(Dart.T(20), 3)).ToList();
            var seqB = Enumerable.Range(0, 50).Select(_ => b.Throw(Dart.T(20), 3)).ToList();

            Assert.Equal(seqA, seqB);
        }

        [Fact]
        public void ChooseTarget_ScoringPhase_AimsT20()
        {
            var game = X01();
            var bot = new SimpleBot(new SeededRandomProvider(1));

            Assert.Equal(Dart.T(20), bot.ChooseTarget(game.State, 0));
        }

        [Fact]
        public void ChooseTarget_OnFinish_FollowsCheckoutRoute()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20 Miss Miss Miss T20 T7");   // Alice 40, 1 Dart übrig
            var bot = new SimpleBot(new SeededRandomProvider(1));

            Assert.Equal(Dart.D(20), bot.ChooseTarget(game.State, 0));
        }

        [Fact]
        public void ChooseTarget_NoCheckout_SetsUpDouble()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20 Miss Miss Miss T20 S20");  // Alice 41, 1 Dart übrig -> kein Ein-Dart-Finish
            var bot = new SimpleBot(new SeededRandomProvider(1));

            // Höchstes Single, das ein gerades Double (≤ 40) übrig lässt: 41 - 19 = 22 (D11)
            Assert.Equal(Dart.S(19), bot.ChooseTarget(game.State, 0));
        }

        [Fact]
        public void ChooseTarget_Cricket_ClosesFromTwentyDown()
        {
            var game = new GameDriver(new CricketSettings());
            var bot = new SimpleBot(new SeededRandomProvider(1));
            Assert.Equal(Dart.T(20), bot.ChooseTarget(game.State, 0));

            game.Throws("T20");
            Assert.Equal(Dart.T(19), bot.ChooseTarget(game.State, 0));
        }

        [Fact]
        public void ChooseTarget_TrainingModes_AimAtRequiredTarget()
        {
            var bot = new SimpleBot(new SeededRandomProvider(1));

            Assert.Equal(Dart.S(1), bot.ChooseTarget(new GameDriver(new AroundTheClockSettings()).State, 0));
            Assert.Equal(Dart.D(1), bot.ChooseTarget(new GameDriver(new Bobs27Settings()).State, 0));
            Assert.Equal(Dart.T(19), bot.ChooseTarget(new GameDriver(new SegmentTrainingSettings { Target = Dart.T(19), DartCount = 9 }).State, 0));
        }
    }
}
