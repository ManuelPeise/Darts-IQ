using Shared.Models.Internal.Bot;

namespace Logic.Bots.Engines
{
    /// <summary>
    /// Form je Aufnahme (Streuungsfaktor): Tagesform-Rauschen (Konstanz, Fokus), Durchhänger (Resilience)
    /// und Lauf nach starken Aufnahmen (Confidence). Für alle Darts einer Aufnahme gleich.
    /// </summary>
    public static class FormEngine
    {
        public const double MinFactor = 0.75;
        public const double MaxFactor = 1.6;

        public static double Factor(BotSituation s)
        {
            var profile = s.Context.Profile;
            var personality = profile.Personality;
            var turns = s.OwnCompletedTurns;

            // Rauschen: je konstanter, desto kleiner; lange Legs zehren an Spielern mit wenig Fokus.
            var consistency = 0.6 * profile.Skill.ScoringConsistency + 0.4 * personality.Consistency;
            var noise = 0.02 + 0.30 * (1 - consistency / 100.0);
            noise *= 1 + Math.Min(turns.Count, 15) / 15.0 * (1 - personality.Focus / 100.0) * 0.3;

            var random = new Random(TurnSeed(s));
            var (gauss, _) = Simulation.ThrowSimulator.NextGaussianPair(random);
            var factor = Math.Exp(gauss * noise);

            // Durchhänger: aufeinanderfolgende schwache Aufnahmen (unter 60 % des Erwarteten).
            var weak = SkillModel.ExpectedAverage(profile.Skill.Overall) * 0.6;
            var slump = turns.AsEnumerable().Reverse().TakeWhile(t => t.Points < weak).Take(3).Count();
            factor *= 1 + slump * 0.05 * (1 - personality.Resilience / 100.0);

            // Lauf: nach einer Aufnahme ab 100 etwas sicherer.
            if (turns.Count > 0 && turns[^1].Points >= 100)
            {
                factor *= 1 - 0.04 * personality.Confidence / 100.0;
            }

            return Math.Clamp(factor, MinFactor, MaxFactor);
        }

        /// <summary>Seed je Aufnahme: Spiel/Teilnehmer, Leg und Nummer der Aufnahme.</summary>
        private static int TurnSeed(BotSituation s)
        {
            unchecked
            {
                return s.Context.MatchSeed * 31 + s.State.CurrentLegNumber * 1009 + s.OwnCompletedTurns.Count * 7919;
            }
        }
    }
}
