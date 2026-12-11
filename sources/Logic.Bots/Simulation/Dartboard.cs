using Shared.Models.Internal.Game;

namespace Logic.Bots.Simulation
{
    /// <summary>
    /// Geometrie einer Steeldart-Scheibe (Standardmaße in mm, Mittelpunkt 0/0, y nach oben, 20 oben).
    /// Wandelt Treffpunkte in Felder um und liefert den Zielpunkt eines Feldes.
    /// </summary>
    public static class Dartboard
    {
        public const double BullseyeRadius = 6.35;
        public const double OuterBullRadius = 15.9;
        public const double TripleInner = 99;
        public const double TripleOuter = 107;
        public const double DoubleInner = 162;
        public const double DoubleOuter = 170;

        /// <summary>Segmente im Uhrzeigersinn, beginnend oben.</summary>
        public static readonly int[] Order = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5];

        private const double SegmentAngle = 360.0 / 20;

        /// <summary>Feld am Treffpunkt.</summary>
        public static Dart FieldAt(double x, double y)
        {
            var r = Math.Sqrt(x * x + y * y);
            if (r <= BullseyeRadius) return Dart.Bullseye;
            if (r <= OuterBullRadius) return Dart.OuterBull;
            if (r > DoubleOuter) return Dart.Miss;

            var angle = Math.Atan2(x, y) * 180 / Math.PI; // 0° = oben, im Uhrzeigersinn
            var index = (int)(((angle + SegmentAngle / 2) % 360 + 360) % 360 / SegmentAngle);
            var segment = Order[index];

            if (r is >= TripleInner and <= TripleOuter) return Dart.T(segment);
            if (r >= DoubleInner) return Dart.D(segment);
            return Dart.S(segment);
        }

        /// <summary>
        /// Zielpunkt für ein Feld: Mitte des Rings im Segment. Singles: großes äußeres Single-Feld,
        /// Bull/25: Mittelpunkt. Miss: außerhalb der Scheibe.
        /// </summary>
        public static (double X, double Y) AimPoint(Dart target)
        {
            if (target.IsMiss) return (0, DoubleOuter + 40);
            if (target.Segment == Dart.BullSegment) return (0, 0);

            var radius = target.Multiplier switch
            {
                3 => (TripleInner + TripleOuter) / 2,
                2 => (DoubleInner + DoubleOuter) / 2,
                _ => (TripleOuter + DoubleInner) / 2
            };
            var angle = Array.IndexOf(Order, target.Segment) * SegmentAngle * Math.PI / 180;
            return (radius * Math.Sin(angle), radius * Math.Cos(angle));
        }
    }
}
