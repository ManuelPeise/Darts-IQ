using Logic.Bots.Engines;
using Logic.Bots.Learning;
using Logic.Bots.Simulation;
using Logic.Bots.Style;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Tests.Unit.Bots
{
    public class StyleProfilerTests
    {
        private static GameEvidence Game(int[]? turns = null, Dictionary<Dart, (int, int)>? doubles = null, int matchAttempts = 0, int matchHits = 0)
            => new()
            {
                IsX01 = true,
                ScoringTurns = turns ?? Enumerable.Repeat(60, 10).ToArray(),
                Doubles = doubles ?? new Dictionary<Dart, (int, int)>(),
                MatchDartAttempts = matchAttempts,
                MatchDartHits = matchHits,
                Darts = 60
            };

        [Fact]
        public void Overall_FollowsScoringAverage_ConstantPlayerIsConsistent()
        {
            var style = StyleProfiler.Aggregate([Game(), Game(), Game()]);

            var (skill, personality, strength) = StyleProfiler.Build(style, new BotPersonality());

            Assert.True(style.Enough);
            Assert.Equal(44, skill.Overall);                    // (60 − 25) / 0,8
            Assert.Equal(2, strength);
            Assert.Equal(100, skill.ScoringConsistency);        // immer genau 60
            Assert.Equal(100, personality.Consistency);
        }

        [Fact]
        public void Doubles_ReproduceTheObservedRate_AndFindFavorites()
        {
            var doubles = new Dictionary<Dart, (int, int)> { [Dart.D(16)] = (20, 8), [Dart.D(8)] = (20, 2) };
            var style = StyleProfiler.Aggregate([Game(doubles: doubles), Game(), Game()]);

            var (skill, _, _) = StyleProfiler.Build(style, new BotPersonality());

            Assert.True(skill.FieldModifiers["D16"] > 0);
            Assert.True(skill.FieldModifiers["D8"] < 0);
            // Ohne Feldstärken trifft der Bot im Schnitt etwa die beobachteten 25 %.
            var plain = skill with { FieldModifiers = new Dictionary<string, int>() };
            var predicted = (ThrowSimulator.HitProbability(Dart.D(16), SkillModel.FieldSigma(plain, Dart.D(16)))
                             + ThrowSimulator.HitProbability(Dart.D(8), SkillModel.FieldSigma(plain, Dart.D(8)))) / 2;
            Assert.InRange(predicted, 0.20, 0.30);
        }

        [Fact]
        public void WeakMatchDarts_LowerPressureResistance()
        {
            var doubles = new Dictionary<Dart, (int, int)> { [Dart.D(20)] = (24, 9) };
            var style = StyleProfiler.Aggregate([Game(doubles: doubles, matchAttempts: 8, matchHits: 1), Game(), Game()]);

            var (_, personality, _) = StyleProfiler.Build(style, new BotPersonality());

            Assert.True(personality.PressureResistance < 40);
            Assert.True(personality.ClutchFactor <= personality.PressureResistance);
        }

        [Fact]
        public void TooFewGames_IsNotEnough()
        {
            Assert.False(StyleProfiler.Aggregate([Game(), Game()]).Enough);
        }
    }
}
