using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Bots.Engines
{
    /// <summary>
    /// Druck p ∈ [0, 1] aus der Spielsituation und seine Wirkung auf die Streuung.
    /// Bewusst einfache, begrenzte Formeln (siehe docs/bot-concept.md, Abschnitt 2.5).
    /// </summary>
    public static class PressureEngine
    {
        public const double MatchDart = 0.6;
        public const double LegDart = 0.35;
        public const double OpponentOnFinish = 0.15;
        public const double DecidingLeg = 0.2;
        public const double PerLegBehind = 0.05;
        public const double MaxBehind = 0.15;
        public const double PerDartInFinishTurn = 0.05;

        /// <summary>Außerhalb des Finish wirkt die Spiellage nur abgeschwächt (Punkten ist weniger nervenaufreibend).</summary>
        public const double ScoringShare = 0.3;

        public const double MinFactor = 0.7;
        public const double MaxFactor = 1.8;

        public static double Pressure(BotSituation s, Dart target)
        {
            if (s.X01 == null)
            {
                return 0;
            }

            var context = 0.0;
            if (s.OpponentIndexes.Any(i => s.X01.GetRemaining(i) <= 100))
            {
                context += OpponentOnFinish;
            }

            if (s.LegsToWin > 1 && Enumerable.Range(0, s.State.Setup.Participants.Count).All(i => s.LegsWon(i) == s.LegsToWin - 1))
            {
                context += DecidingLeg;
            }

            var leader = s.OpponentIndexes.Select(s.LegsWon).DefaultIfEmpty(0).Max();
            context += Math.Min(MaxBehind, Math.Max(0, leader - s.OwnLegsWon) * PerLegBehind);

            if (!s.OnFinish)
            {
                return Math.Clamp(context * ScoringShare, 0, 1);
            }

            var finish = s.OwnLegsWon + 1 >= s.LegsToWin ? MatchDart : LegDart;
            // Der Dart, der direkt checkt, wiegt voll – ein Stelldart auf dem Weg dahin weniger.
            var checksOut = target.Score == s.Remaining && (!s.DoubleOut || target.IsDouble);
            var p = finish * (checksOut ? 1 : 0.6) + context + s.DartsThrownThisTurn * PerDartInFinishTurn;
            return Math.Clamp(p, 0, 1);
        }

        /// <summary>
        /// Streuungsfaktor: geringe Druckresistenz vergrößert die Streuung (bis +80 %),
        /// ein hoher Clutch-Faktor verbessert in großen Momenten (bis −15 %).
        /// </summary>
        public static double Factor(BotPersonality personality, double pressure)
        {
            var factor = 1
                         + pressure * (1 - personality.PressureResistance / 100.0) * 0.8
                         - pressure * (personality.ClutchFactor - 50) / 100.0 * 0.3;
            return Math.Clamp(factor, MinFactor, MaxFactor);
        }
    }
}
