using Logic.Bots.Engines;
using Logic.Bots.Simulation;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Bots.Learning
{
    /// <summary>
    /// Wie sich ein eigener Bot nach einem Spiel entwickelt – bewusst langsam und begrenzt:
    /// kleine Schritte sammeln sich an (ganze Punkte werden sichtbar), Grenzen je Vorlage,
    /// Niederlagen wirken schwächer als Erfolge (siehe docs/bot-concept.md, Abschnitt 2.8).
    /// </summary>
    public static class LearningRules
    {
        /// <summary>Wie weit ein Bot über bzw. unter seine Vorlage wachsen kann.</summary>
        public const int OverallAbove = 15, OverallBelow = 5;
        public const int SkillAbove = 20, SkillBelow = 10;
        public const int FieldLimit = 15;

        public static (BotProfile Profile, IReadOnlyList<BotChange> Changes) Apply(BotProfile current, BotProfile template, GameEvidence evidence)
        {
            var progress = new Dictionary<string, double>(current.Learning.Progress);
            var changes = new List<BotChange>();

            int Step(string key, string label, int value, double delta, int min, int max)
            {
                min = Math.Max(0, min);
                max = Math.Min(100, max);
                var acc = progress.GetValueOrDefault(key) + delta;
                var result = Math.Clamp(value, min, max);
                while (acc >= 1 && result < max) { result++; acc -= 1; }
                while (acc <= -1 && result > min) { result--; acc += 1; }
                // An der Grenze sammelt sich nichts weiter an.
                if ((result == max && acc > 0) || (result == min && acc < 0)) acc = 0;
                progress[key] = Math.Round(Math.Clamp(acc, -0.99, 0.99), 4);
                if (result != value) changes.Add(new BotChange(key, label, value, result));
                return result;
            }

            var skill = current.Skill;
            var t = template.Skill;

            // ---------------- Skill: Erfahrung + Abgleich mit der erwarteten Trefferquote
            var overall = Step("skill.overall", "Overall", skill.Overall,
                evidence.IsX01 ? 0.3 + (evidence.Won ? 0.2 : 0) : 0.15,
                t.Overall - OverallBelow, t.Overall + OverallAbove);

            var scoring = skill.Scoring;
            if (evidence.TrebleAttempts >= 6)
            {
                var expected = ThrowSimulator.HitProbability(Dart.T(20), SkillModel.FieldSigma(skill, Dart.T(20)));
                var rate = (double)evidence.TrebleHits / evidence.TrebleAttempts;
                scoring = Step("skill.scoring", "Scoring", skill.Scoring, Math.Clamp((rate - expected) * 3, -0.5, 0.5) + 0.1,
                    t.Scoring - SkillBelow, t.Scoring + SkillAbove);
            }

            var doubles = skill.Doubles;
            var fields = new Dictionary<string, int>(skill.FieldModifiers);
            if (evidence.DoubleAttempts >= 3)
            {
                var expected = evidence.Doubles.Sum(d => d.Value.Attempts * ThrowSimulator.HitProbability(d.Key, SkillModel.FieldSigma(skill, d.Key)))
                               / evidence.DoubleAttempts;
                var rate = (double)evidence.DoubleHits / evidence.DoubleAttempts;
                doubles = Step("skill.doubles", "Doubles", skill.Doubles, Math.Clamp((rate - expected) * 3, -0.5, 0.5) + 0.1,
                    t.Doubles - SkillBelow, t.Doubles + SkillAbove);
            }

            // Lieblingsdoubles entstehen: Treffer stärken das Feld, Fehlwürfe schwächen es etwas.
            foreach (var (field, (attempts, hits)) in evidence.Doubles)
            {
                var name = field.ToString();
                var delta = Math.Clamp(0.4 * hits - 0.1 * (attempts - hits), -1, 1);
                var value = Step($"field.{name}", name, fields.GetValueOrDefault(name), delta, -FieldLimit, FieldLimit);
                if (value == 0) fields.Remove(name); else fields[name] = value;
            }

            var checkout = Step("skill.checkout", "Checkout", skill.Checkout, Math.Min(0.4, 0.2 * evidence.LegsWon),
                t.Checkout - SkillBelow, t.Checkout + SkillAbove);

            // ---------------- Persönlichkeit: Ereignisse, Niederlagen wiegen leichter
            var pers = current.Personality;
            var expectedAverage = SkillModel.ExpectedAverage(skill.Overall);
            var personality = pers with
            {
                Confidence = Step("personality.confidence", "Selbstvertrauen", pers.Confidence, evidence.Won ? 0.4 : -0.1, 0, 100),
                PressureResistance = Step("personality.pressureResistance", "Nervenstärke", pers.PressureResistance,
                    (evidence.LegsWon > 0 ? 0.2 : 0) - (!evidence.Won && evidence.DoubleAttempts - evidence.DoubleHits >= 6 ? 0.15 : 0), 0, 100),
                Resilience = Step("personality.resilience", "Comeback", pers.Resilience, evidence.CameBack ? 0.4 : 0, 0, 100),
                ClutchFactor = Step("personality.clutchFactor", "Clutch", pers.ClutchFactor, evidence.WonDecider ? 0.3 : 0, 0, 100),
                Focus = Step("personality.focus", "Fokus", pers.Focus, evidence.ThreeDartAverage >= expectedAverage ? 0.1 : 0, 0, 100)
            };

            var next = current with
            {
                Skill = skill with { Overall = overall, Scoring = scoring, Doubles = doubles, Checkout = checkout, FieldModifiers = fields },
                Personality = personality,
                Learning = current.Learning with
                {
                    GamesPlayed = current.Learning.GamesPlayed + 1,
                    GamesWon = current.Learning.GamesWon + (evidence.Won ? 1 : 0),
                    Progress = progress
                }
            };
            return (next, changes);
        }
    }
}
