using Shared.Models.External.Statistics;
using Shared.Models.Internal.Game;
using Shared.Models.Internal.Statistics;

namespace Logic.Statistics
{
    /// <summary>Abweichung von der Mitte eines Doppels auf der Scheibe in Normmaßen.</summary>
    internal static class DoubleGeometry
    {
        /// <summary>Darunter wäre eine „typische“ Abweichung Zufall.</summary>
        internal const int MinDarts = 5;

        private const double DoubleCenterMm = 166;

        /// <summary>Weiter entfernt war der Dart vermutlich nicht auf dieses Doppel gezielt (z. B. Bouncer, bewusst gestellt).</summary>
        private const double MaxDistanceMm = 60;

        /// <summary>Segmente im Uhrzeigersinn ab 20 (oben).</summary>
        private static readonly int[] Order = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5];

        public static CheckoutDeviationDto? Deviation(Dart target, IReadOnlyList<DartPosition> positions)
        {
            var index = Array.IndexOf(Order, target.Segment);
            if (index < 0)
            {
                return null; // Bull hat kein Innen und Außen
            }

            var angle = index * Math.PI / 10;
            var (sin, cos) = (Math.Sin(angle), Math.Cos(angle));
            var offsets = positions
                .Select(p => (Outward: p.XMm * sin + p.YMm * cos - DoubleCenterMm, Clockwise: p.XMm * cos - p.YMm * sin))
                .Where(o => Math.Sqrt(o.Outward * o.Outward + o.Clockwise * o.Clockwise) <= MaxDistanceMm)
                .ToList();

            return offsets.Count < MinDarts
                ? null
                : new CheckoutDeviationDto
                {
                    Darts = offsets.Count,
                    OutwardMm = Math.Round(Median(offsets.Select(o => o.Outward)), 1),
                    ClockwiseMm = Math.Round(Median(offsets.Select(o => o.Clockwise)), 1)
                };
        }

        private static double Median(IEnumerable<double> values)
        {
            var sorted = values.Order().ToList();
            var middle = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        }
    }
}
