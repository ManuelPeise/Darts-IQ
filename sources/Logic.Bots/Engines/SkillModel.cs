using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Bots.Engines
{
    /// <summary>
    /// Übersetzt Skill-Werte in Streuung (σ in mm). Kalibriert per Simulation (Ziel T20):
    /// erwarteter 3-Dart-Average beim Punkten ≈ 25 + 0,8 · Overall (Overall 50 ≈ 65, 80 ≈ 89, 100 ≈ 105).
    /// </summary>
    public static class SkillModel
    {
        /// <summary>σ für Overall 0, 10, …, 100 (Simulation, 60 000 Würfe je Stützpunkt).</summary>
        private static readonly double[] SigmaTable = [86.9, 52.1, 30.1, 21.7, 17.7, 15.0, 12.9, 11.3, 9.9, 8.7, 7.6];

        /// <summary>Wie stark ein Teil-Skill (Scoring/Doubles/Bull) gegenüber Overall wirkt.</summary>
        private const double AttributeWeight = 0.9;

        /// <summary>Wie stark Feld-Stärken/-Schwächen wirken (+10 ≈ 14 % weniger Streuung).</summary>
        private const double FieldWeight = 1.5;

        public static double ExpectedAverage(int overall) => 25 + 0.8 * Math.Clamp(overall, 0, 100);

        /// <summary>Grundstreuung aus Overall (logarithmisch zwischen den Stützpunkten interpoliert).</summary>
        public static double BaseSigma(int overall)
        {
            var o = Math.Clamp(overall, 0, 100) / 10.0;
            var i = Math.Min((int)o, SigmaTable.Length - 2);
            var t = o - i;
            return Math.Exp(Math.Log(SigmaTable[i]) * (1 - t) + Math.Log(SigmaTable[i + 1]) * t);
        }

        /// <summary>Streuung für ein bestimmtes Zielfeld – ohne Form und Druck.</summary>
        public static double FieldSigma(BotSkill skill, Dart target)
        {
            var attribute = target.Segment == Dart.BullSegment ? skill.Bull
                : target.Multiplier == 3 ? skill.Scoring
                : target.Multiplier == 2 ? skill.Doubles
                : skill.Overall;

            var sigma = BaseSigma(skill.Overall) * Math.Exp(-(attribute - skill.Overall) / 100.0 * AttributeWeight);
            if (skill.FieldModifiers.TryGetValue(target.ToString(), out var modifier))
            {
                sigma *= Math.Exp(-modifier / 100.0 * FieldWeight);
            }

            return sigma;
        }
    }
}
