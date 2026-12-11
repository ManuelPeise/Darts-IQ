using Shared.Models.Internal.Game;

namespace Logic.Bots.Simulation
{
    /// <summary>
    /// Wurf als Streuung um den Zielpunkt: Treffpunkt = Ziel + Normalverteilung(σ) in x und y.
    /// Nachbarfelder, Single statt Triple, Würfe neben das Double usw. ergeben sich aus der Geometrie.
    /// </summary>
    public static class ThrowSimulator
    {
        /// <summary>Feste Stichprobe aus Standard-Normalpunkten für reproduzierbare Trefferwahrscheinlichkeiten.</summary>
        private static readonly (double X, double Y)[] Samples = CreateSamples(1024, 20261211);

        public static Dart Throw(Dart target, double sigma, Random random)
        {
            var (x, y) = Dartboard.AimPoint(target);
            var (nx, ny) = NextGaussianPair(random);
            return Dartboard.FieldAt(x + nx * sigma, y + ny * sigma);
        }

        /// <summary>Wahrscheinlichkeit, genau das Zielfeld zu treffen (Bull/25: auch das jeweils andere Bull zählt nicht).</summary>
        public static double HitProbability(Dart target, double sigma)
        {
            if (target.IsMiss) return 1;
            var (x, y) = Dartboard.AimPoint(target);
            var hits = 0;
            foreach (var (nx, ny) in Samples)
            {
                if (Dartboard.FieldAt(x + nx * sigma, y + ny * sigma) == target) hits++;
            }

            return (double)hits / Samples.Length;
        }

        /// <summary>Box-Muller: zwei unabhängige Standard-Normalwerte.</summary>
        public static (double X, double Y) NextGaussianPair(Random random)
        {
            var u1 = 1.0 - random.NextDouble(); // (0, 1]
            var u2 = random.NextDouble();
            var radius = Math.Sqrt(-2.0 * Math.Log(u1));
            var angle = 2.0 * Math.PI * u2;
            return (radius * Math.Cos(angle), radius * Math.Sin(angle));
        }

        private static (double X, double Y)[] CreateSamples(int count, int seed)
        {
            var random = new Random(seed);
            return Enumerable.Range(0, count).Select(_ => NextGaussianPair(random)).ToArray();
        }
    }
}
