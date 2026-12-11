using Logic.Bots;
using Logic.Bots.Engines;
using Logic.Bots.Simulation;
using Logic.Game.Engine;
using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Tests.Unit.Bots
{
    public class BotSimulationTests
    {
        private const long BotId = 1;
        private const long GuestId = 2;
        private static readonly SystemBotCatalog Catalog = new();

        /// <summary>Stand nach den angegebenen Aufnahmen (Bot = Index 0, Gast = Index 1).</summary>
        private static GameState Replay(int startScore, params (long Participant, string Darts)[] turns)
        {
            var setup = new GameSetup(new X01Settings { StartScore = startScore, LegsToWin = 3 },
                [new ParticipantInfo(BotId, "Bot"), new ParticipantInfo(GuestId, "Gast")]);
            var darts = new List<RecordedDart>();
            foreach (var (participant, text) in turns)
            {
                var first = true;
                foreach (var dart in text.Split(' '))
                {
                    darts.Add(new RecordedDart(Guid.NewGuid(), darts.Count + 1, participant, Dart.Parse(dart), first));
                    first = false;
                }
            }

            return new ThrowEngine().Replay(setup, new ThrowLog(darts, darts.Count));
        }

        private static BotSituation Situation(GameState state, string botKey, int seed = 1)
            => new(new BotContext(state, 0, Catalog.Find(botKey)!, seed, 99));

        // ---------------- Scheibe

        [Fact]
        public void AimPoint_LiesInItsOwnField_ForEveryField()
        {
            var fields = Dartboard.Order.SelectMany(s => new[] { Dart.S(s), Dart.D(s), Dart.T(s) }).Append(Dart.Bullseye);
            foreach (var field in fields)
            {
                var (x, y) = Dartboard.AimPoint(field);
                Assert.Equal(field, Dartboard.FieldAt(x, y));
            }
        }

        [Fact]
        public void FieldAt_KnownPoints()
        {
            Assert.Equal(Dart.T(20), Dartboard.FieldAt(0, 103));
            Assert.Equal(Dart.Bullseye, Dartboard.FieldAt(1, 1));
            Assert.Equal(Dart.OuterBull, Dartboard.FieldAt(0, 10));
            Assert.Equal(Dart.D(3), Dartboard.FieldAt(0, -166));
            Assert.Equal(Dart.D(6), Dartboard.FieldAt(166, 0));
            Assert.Equal(Dart.Miss, Dartboard.FieldAt(0, 200));
        }

        // ---------------- Skill → Streuung

        [Fact]
        public void BaseSigma_DecreasesWithOverall()
        {
            var sigmas = Enumerable.Range(0, 101).Select(SkillModel.BaseSigma).ToList();
            Assert.True(sigmas.Zip(sigmas.Skip(1)).All(p => p.First > p.Second));
            Assert.Equal(15.0, SkillModel.BaseSigma(50), 1);
        }

        [Theory]
        [InlineData(20)]
        [InlineData(50)]
        [InlineData(80)]
        public void Calibration_ScoringAverageMatchesOverall(int overall)
        {
            var random = new Random(overall);
            var sigma = SkillModel.BaseSigma(overall);
            var points = Enumerable.Range(0, 30_000).Sum(_ => ThrowSimulator.Throw(Dart.T(20), sigma, random).Score);

            var average = points * 3.0 / 30_000;

            Assert.InRange(average, SkillModel.ExpectedAverage(overall) - 4, SkillModel.ExpectedAverage(overall) + 4);
        }

        [Fact]
        public void HitProbability_FollowsSkillAndFieldStrengths()
        {
            double DoubleRate(string key) => ThrowSimulator.HitProbability(Dart.D(16), SkillModel.FieldSigma(Catalog.Find(key)!.Skill, Dart.D(16)));

            Assert.True(DoubleRate("professional") > DoubleRate("choker"));
            Assert.True(DoubleRate("choker") > DoubleRate("rookie"));
            // Finisher (Overall 65, Doubles 85, D16 +8) trifft D16 besser als der stärkere Scorer (Overall 70, Doubles 45).
            Assert.True(DoubleRate("finisher") > DoubleRate("scorer"));
        }

        // ---------------- Druck

        [Fact]
        public void Pressure_LegDartIsHigh_ScoringIsCalm()
        {
            var onFinish = Replay(301, (BotId, "T20 T20 T20"), (GuestId, "S1 S1 S1"), (BotId, "T20 S20 S1"), (GuestId, "S1 S1 S1"));
            var scoring = Replay(501);

            Assert.Equal(PressureEngine.LegDart, PressureEngine.Pressure(Situation(onFinish, "choker"), Dart.D(20)), 3);
            Assert.Equal(0, PressureEngine.Pressure(Situation(scoring, "choker"), Dart.T(20)));
        }

        [Fact]
        public void PressureFactor_ChokerSuffers_ProfessionalStaysCalm()
        {
            var choker = PressureEngine.Factor(Catalog.Find("choker")!.Personality, PressureEngine.MatchDart);
            var professional = PressureEngine.Factor(Catalog.Find("professional")!.Personality, PressureEngine.MatchDart);

            Assert.True(choker > 1.4);
            Assert.InRange(professional, 0.95, 1.1);
            Assert.Equal(1.0, PressureEngine.Factor(Catalog.Find("choker")!.Personality, 0));
        }

        // ---------------- Zielwahl

        [Fact]
        public void Decision_OnFinish_TakesARouteFromTheSuggestions()
        {
            var state = Replay(301, (BotId, "T20 T20 T20"), (GuestId, "S1 S1 S1"), (BotId, "T20 S20 S1"), (GuestId, "S1 S1 S1")); // Rest 40

            var target = DecisionEngine.ChooseTarget(Situation(state, "finisher"));

            Assert.Contains(state.Suggestions, r => r.Darts[0] == target);
        }

        [Fact]
        public void Decision_NoFinishThisTurn_SetsUpFavoriteDouble()
        {
            // 301 − 180 − 73 = 48, noch ein Dart: kein Checkout möglich → S16 für die D16 des Finishers.
            var state = Replay(301, (BotId, "T20 T20 T20"), (GuestId, "S1 S1 S1"), (BotId, "T20 S13"));

            Assert.Empty(state.Suggestions);
            Assert.Equal(Dart.S(16), DecisionEngine.ChooseTarget(Situation(state, "finisher")));
        }

        [Fact]
        public void Decision_Scoring_AimsTreble20_OtherModesFallBack()
        {
            Assert.Equal(Dart.T(20), DecisionEngine.ChooseTarget(Situation(Replay(501), "scorer")));
        }

        [Fact]
        public void Decision_LowCheckoutSkill_TakesStandardRoute()
        {
            var state = Replay(301, (BotId, "T20 T20 T20"), (GuestId, "S1 S1 S1"), (BotId, "T20 S20 S1"), (GuestId, "S1 S1 S1"));

            Assert.Equal(state.Suggestions[0], DecisionEngine.ChooseRoute(Situation(state, "rookie")));
        }

        // ---------------- Gehirn

        [Fact]
        public void Brain_IsDeterministicPerSeed_AndVariesAcrossSeeds()
        {
            var brain = new BotBrain(Substitute.For<IBotPlayer>());
            var state = Replay(501);
            var profile = Catalog.Find("choker")!;

            var first = brain.NextDart(new BotContext(state, 0, profile, 7, 99));
            var again = brain.NextDart(new BotContext(state, 0, profile, 7, 99));
            var variety = Enumerable.Range(0, 200).Select(seed => brain.NextDart(new BotContext(state, 0, profile, seed, 99))).Distinct().Count();

            Assert.Equal(first, again);
            Assert.True(variety >= 3);
        }

        [Fact]
        public void Brain_StrongerBotsScoreMore()
        {
            var brain = new BotBrain(Substitute.For<IBotPlayer>());
            var state = Replay(501);

            double Average(string key) => Enumerable.Range(0, 3000)
                .Average(seed => brain.NextDart(new BotContext(state, 0, Catalog.Find(key)!, seed, seed)).Score) * 3;

            var rookie = Average("rookie");
            var choker = Average("choker");
            var machine = Average("machine");

            Assert.True(rookie < choker && choker < machine, $"{rookie:0.0} < {choker:0.0} < {machine:0.0}");
        }
    }
}
