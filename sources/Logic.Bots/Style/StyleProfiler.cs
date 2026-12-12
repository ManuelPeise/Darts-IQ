using Logic.Bots.Engines;
using Logic.Bots.Learning;
using Logic.Bots.Simulation;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Bots.Style
{
    /// <summary>
    /// „Spielt wie ich“: leitet aus den Spielen eines Spielers ein Bot-Profil ab. Jeder Wert wird so gewählt,
    /// dass die Simulation die beobachtete Quote wiedergibt (Overall aus dem Scoring-Average,
    /// Scoring aus der T20-Quote, Doubles und Lieblingsfelder aus den Versuchen aufs Double).
    /// </summary>
    public static class StyleProfiler
    {
        public const int MinGames = 3;
        public const int MinDarts = 90;
        public const int MinFieldAttempts = 6;
        public const int MinPressureAttempts = 4;

        public sealed record PlayerStyle(
            int Games,
            int Darts,
            double? ScoringAverage,
            int TrebleAttempts,
            int TrebleHits,
            IReadOnlyDictionary<Dart, (int Attempts, int Hits)> Doubles,
            int MatchDartAttempts,
            int MatchDartHits,
            double? TurnVariation)
        {
            public int DoubleAttempts => Doubles.Values.Sum(d => d.Attempts);
            public int DoubleHits => Doubles.Values.Sum(d => d.Hits);
            public bool Enough => Games >= MinGames && Darts >= MinDarts;
        }

        public static PlayerStyle Aggregate(IReadOnlyList<GameEvidence> games)
        {
            var doubles = new Dictionary<Dart, (int Attempts, int Hits)>();
            foreach (var (field, (a, h)) in games.SelectMany(g => g.Doubles))
            {
                var (sa, sh) = doubles.GetValueOrDefault(field);
                doubles[field] = (sa + a, sh + h);
            }

            var turns = games.SelectMany(g => g.ScoringTurns).ToList();
            var gameAverages = games.Where(g => g.ThreeDartAverage != null).Select(g => g.ThreeDartAverage!.Value).ToList();
            double? average = turns.Count >= 10 ? turns.Average()
                : gameAverages.Count > 0 ? gameAverages.Average()
                : null;
            double? variation = null;
            if (turns.Count >= 10 && turns.Average() > 0)
            {
                var mean = turns.Average();
                variation = Math.Sqrt(turns.Average(t => (t - mean) * (t - mean))) / mean;
            }

            return new PlayerStyle(
                games.Count,
                games.Sum(g => g.Darts),
                average,
                games.Sum(g => g.TrebleAttempts),
                games.Sum(g => g.TrebleHits),
                doubles,
                games.Sum(g => g.MatchDartAttempts),
                games.Sum(g => g.MatchDartHits),
                variation);
        }

        /// <summary>Profil zum Spielstil; die Persönlichkeit nimmt alles, was sich nicht messen lässt, von <paramref name="basePersonality"/>.</summary>
        public static (BotSkill Skill, BotPersonality Personality, int StrengthLevel) Build(PlayerStyle style, BotPersonality basePersonality)
        {
            var overall = style.ScoringAverage is { } avg ? Clamp((avg - 25) / 0.8) : 30;
            var skill = new BotSkill { Overall = overall, Scoring = overall, Doubles = overall, Bull = overall, Checkout = overall };

            if (style.TrebleAttempts >= 20)
            {
                var rate = (double)style.TrebleHits / style.TrebleAttempts;
                skill = skill with { Scoring = Fit(v => Rate(skill with { Scoring = v }, Dart.T(20)), rate) };
            }

            var fields = new Dictionary<string, int>();
            if (style.DoubleAttempts >= 10)
            {
                var rate = (double)style.DoubleHits / style.DoubleAttempts;
                var doubles = Fit(v => Expected(skill with { Doubles = v }, style.Doubles), rate);
                skill = skill with { Doubles = doubles, Checkout = (doubles + overall) / 2 };

                // Lieblings- und Problemdoubles (genug Versuche): Feldstärke so, dass die Quote passt.
                foreach (var (field, (a, h)) in style.Doubles.Where(d => d.Value.Attempts >= MinFieldAttempts))
                {
                    var fieldRate = (double)h / a;
                    var modifier = Fit(m => Rate(skill with { FieldModifiers = new Dictionary<string, int> { [field.ToString()] = m } }, field),
                        fieldRate, -LearningRules.FieldLimit, LearningRules.FieldLimit);
                    if (modifier != 0) fields[field.ToString()] = modifier;
                }
            }

            var consistency = style.TurnVariation is { } cv ? Clamp(100 * (1 - (cv - 0.25) / 0.75)) : 50;
            skill = skill with { ScoringConsistency = consistency, FieldModifiers = fields };

            var personality = basePersonality with { Consistency = consistency };
            var otherAttempts = style.DoubleAttempts - style.MatchDartAttempts;
            if (style.MatchDartAttempts >= MinPressureAttempts && otherAttempts >= MinPressureAttempts && style.DoubleHits > 0)
            {
                // Trifft er Match-Darts besser oder schlechter als andere Darts aufs Double?
                var matchRate = (double)style.MatchDartHits / style.MatchDartAttempts;
                var otherRate = (double)(style.DoubleHits - style.MatchDartHits) / otherAttempts;
                var ratio = otherRate > 0 ? matchRate / otherRate : 1;
                personality = personality with
                {
                    PressureResistance = Clamp(50 + (ratio - 1) * 80),
                    ClutchFactor = Clamp(50 + (ratio - 1) * 100)
                };
            }

            return (skill, personality, StrengthOf(overall));
        }

        public static int StrengthOf(int overall) => overall switch
        {
            < 25 => 1,
            < 45 => 2,
            < 60 => 3,
            < 75 => 4,
            _ => 5
        };

        private static double Rate(BotSkill skill, Dart field) => ThrowSimulator.HitProbability(field, SkillModel.FieldSigma(skill, field));

        private static double Expected(BotSkill skill, IReadOnlyDictionary<Dart, (int Attempts, int Hits)> doubles)
        {
            var attempts = doubles.Values.Sum(d => d.Attempts);
            return doubles.Sum(d => d.Value.Attempts * Rate(skill, d.Key)) / attempts;
        }

        /// <summary>Kleinster Wert, dessen Quote die beobachtete erreicht (Quote steigt mit dem Wert).</summary>
        private static int Fit(Func<int, double> rateOf, double observed, int min = 0, int max = 100)
        {
            while (min < max)
            {
                // Nicht (min + max) / 2: bei negativen Werten rundet C# zur Null hin → Endlosschleife.
                var mid = min + (max - min) / 2;
                if (rateOf(mid) < observed) min = mid + 1; else max = mid;
            }

            return min;
        }

        private static int Clamp(double value) => (int)Math.Round(Math.Clamp(value, 0, 100));
    }
}
