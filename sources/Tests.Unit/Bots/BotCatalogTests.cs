using Logic.Bots;
using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Tests.Unit.Bots
{
    public class BotCatalogTests
    {
        private readonly SystemBotCatalog _catalog = new();

        [Fact]
        public void Keys_AreUniqueLowercase()
        {
            var keys = _catalog.SystemBots.Select(b => b.Key).ToList();
            Assert.Equal(keys.Count, keys.Distinct().Count());
            Assert.All(keys, k => Assert.Equal(k.ToLowerInvariant(), k));
        }

        [Fact]
        public void AllValues_AreBetween0And100_AndEveryStrengthLevelExists()
        {
            foreach (var bot in _catalog.SystemBots)
            {
                var s = bot.Skill;
                var p = bot.Personality;
                int[] values = [s.Overall, s.Scoring, s.Doubles, s.Bull, s.Checkout, s.ScoringConsistency,
                    p.Consistency, p.PressureResistance, p.Confidence, p.Aggression, p.Focus, p.Resilience, p.ClutchFactor, p.Adaptability];
                Assert.All(values, v => Assert.InRange(v, 0, 100));
                Assert.InRange(bot.StrengthLevel, 1, 5);
                Assert.False(string.IsNullOrWhiteSpace(bot.Description));
            }

            Assert.Equal([1, 2, 3, 4, 5], _catalog.SystemBots.Select(b => b.StrengthLevel).Distinct().Order());
        }

        [Fact]
        public void Find_IgnoresCase_UnknownIsNull()
        {
            Assert.Equal("professional", _catalog.Find("Professional")?.Key);
            Assert.Null(_catalog.Find("nobody"));
        }

        [Fact]
        public void ProfileJson_RoundTrips()
        {
            var profile = _catalog.Find("finisher")!;

            var copy = BotProfileJson.Deserialize(BotProfileJson.Serialize(profile))!;

            Assert.Equal(profile.Skill.Doubles, copy.Skill.Doubles);
            Assert.Equal(8, copy.Skill.FieldModifiers["D16"]);
            Assert.Equal(profile.Personality, copy.Personality);
            Assert.Equal(profile.Archetype, copy.Archetype);
        }

        [Fact]
        public void ProfileJson_MissingFields_GetDefaults()
        {
            var profile = BotProfileJson.Deserialize("""{"key":"x","name":"X"}""")!;

            Assert.Equal(50, profile.Skill.Overall);
            Assert.Equal(50, profile.Personality.PressureResistance);
        }

        [Fact]
        public void Brain_Phase1_UsesLegacyBotWithStrengthLevel()
        {
            var legacy = Substitute.For<IBotPlayer>();
            var state = (GameState)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(GameState));
            legacy.ChooseTarget(state, 1).Returns(Dart.T(20));
            legacy.Throw(Dart.T(20), 5).Returns(Dart.T(20));
            var brain = new BotBrain(legacy);

            var dart = brain.NextDart(new BotContext(state, 1, _catalog.Find("machine")!, 42));

            Assert.Equal(Dart.T(20), dart);
        }

        [Fact]
        public void BotLogic_ListsSystemBotsByStrength()
        {
            var bots = new BotLogic(_catalog).GetSystemBots();

            Assert.Equal(_catalog.SystemBots.Count, bots.Count);
            Assert.Equal("rookie", bots[0].Key);
            Assert.True(bots.Zip(bots.Skip(1)).All(p => p.First.StrengthLevel <= p.Second.StrengthLevel));
        }
    }
}
