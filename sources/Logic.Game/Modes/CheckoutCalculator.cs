using System.Collections.Concurrent;
using Shared.Models.Internal.Game;
using Shared.Enums;

namespace Logic.Game.Modes
{
    /// <summary>
    /// Berechnet Checkout-Wege für X01. Sortierung: wenigste Darts → bevorzugtes Finish-Feld → einfachster Aufbau.
    /// Ergebnisse werden zwischengespeichert (deterministisch, threadsicher).
    /// </summary>
    public static class CheckoutCalculator
    {
        public const int MaxDoubleOutCheckout = 170;
        public const int MaxStraightOutCheckout = 180;

        private static readonly Dart[] ScoringDarts =
            Enumerable.Range(1, 20).SelectMany(s => new[] { Dart.S(s), Dart.D(s), Dart.T(s) })
                .Append(Dart.OuterBull)
                .Append(Dart.Bullseye)
                .ToArray();

        /// <summary>Bevorzugte Finish-Doubles (gängige Profi-Präferenz), Bullseye zuletzt.</summary>
        private static readonly int[] PreferredDoubles = [20, 16, 18, 12, 10, 8, 14, 6, 4, 2, 19, 17, 15, 13, 11, 9, 7, 5, 3, 1];

        private static readonly ConcurrentDictionary<(int Remaining, int DartsLeft, X01OutModeEnum OutMode), IReadOnlyList<CheckoutRoute>> Cache = new();

        public static IReadOnlyList<CheckoutRoute> GetRoutes(int remaining, int dartsLeft, X01OutModeEnum outMode, int maxRoutes = 3)
        {
            dartsLeft = Math.Min(dartsLeft, 3);
            var max = outMode == X01OutModeEnum.Double ? MaxDoubleOutCheckout : MaxStraightOutCheckout;

            if (dartsLeft < 1 || remaining < 1 || remaining > max)
            {
                return [];
            }

            return Cache.GetOrAdd((remaining, dartsLeft, outMode), key => Compute(key.Remaining, key.DartsLeft, key.OutMode))
                .Take(maxRoutes)
                .ToList();
        }

        private static IReadOnlyList<CheckoutRoute> Compute(int remaining, int dartsLeft, X01OutModeEnum outMode)
        {
            var finishers = outMode == X01OutModeEnum.Double
                ? ScoringDarts.Where(d => d.IsDouble).ToArray()
                : ScoringDarts;

            var routes = new List<(Dart[] Darts, int FinishRank, int SetupRank)>();

            foreach (var finish in finishers)
            {
                var rest = remaining - finish.Score;
                if (rest < 0)
                {
                    continue;
                }

                if (rest == 0)
                {
                    routes.Add((new[] { finish }, FinishRank(finish, outMode), 0));
                    continue;
                }

                if (dartsLeft >= 2)
                {
                    foreach (var first in ScoringDarts.Where(d => d.Score == rest))
                    {
                        routes.Add((new[] { first, finish }, FinishRank(finish, outMode), SetupRank(first)));
                    }
                }

                if (dartsLeft >= 3)
                {
                    for (var i = 0; i < ScoringDarts.Length; i++)
                    {
                        for (var j = i; j < ScoringDarts.Length; j++)
                        {
                            if (ScoringDarts[i].Score + ScoringDarts[j].Score != rest)
                            {
                                continue;
                            }

                            // Aufbau-Darts: der "bessere" zuerst, damit gleiche Kombinationen nur einmal vorkommen.
                            var (a, b) = SetupRank(ScoringDarts[i]) <= SetupRank(ScoringDarts[j])
                                ? (ScoringDarts[i], ScoringDarts[j])
                                : (ScoringDarts[j], ScoringDarts[i]);

                            routes.Add((new[] { a, b, finish }, FinishRank(finish, outMode), SetupRank(a) + SetupRank(b)));
                        }
                    }
                }
            }

            return routes
                .OrderBy(r => r.Darts.Length)
                .ThenBy(r => r.FinishRank)
                .ThenBy(r => r.SetupRank)
                .Select(r => new CheckoutRoute(r.Darts))
                .ToList();
        }

        private static int FinishRank(Dart finish, X01OutModeEnum outMode)
        {
            if (outMode == X01OutModeEnum.Double)
            {
                return finish.Segment == Dart.BullSegment ? PreferredDoubles.Length : Array.IndexOf(PreferredDoubles, finish.Segment);
            }

            // Straight-Out: große Felder (Single) sind am leichtesten zu treffen.
            return finish.Multiplier switch
            {
                1 when finish.Segment == Dart.BullSegment => 100,
                1 => 0 + (20 - finish.Segment),
                2 when finish.Segment == Dart.BullSegment => 400,
                2 => 200 + (20 - finish.Segment),
                _ => 300 + (20 - finish.Segment)
            };
        }

        /// <summary>Kleiner = besserer Aufbau: hohe Triples vor Singles, Bull und Doubles zuletzt.</summary>
        private static int SetupRank(Dart dart) => dart switch
        {
            { Segment: Dart.BullSegment, Multiplier: 1 } => 45,
            { Segment: Dart.BullSegment } => 50,
            { Multiplier: 3 } => 20 - dart.Segment,
            { Multiplier: 1 } => 20 + (20 - dart.Segment),
            _ => 60 + (20 - dart.Segment)
        };
    }
}
