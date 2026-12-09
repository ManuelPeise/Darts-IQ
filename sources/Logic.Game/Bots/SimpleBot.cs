using Logic.Game.Modes;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Internal.Game;

namespace Logic.Game.Bots
{
    /// <summary>
    /// Einfacher, statischer Bot: feste Trefferwahrscheinlichkeiten je Stärke (1–5), keine Scheiben-Geometrie.
    /// Zielwahl: X01 → Checkout-Weg, sonst Aufbau auf ein Double, sonst T20 · Cricket → eigene offene Ziele, dann punkten ·
    /// Around the Clock / Bob's 27 / Segment-Training → aktuelles Pflichtziel.
    /// </summary>
    public sealed class SimpleBot : IBotPlayer
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 5;

        /// <summary>Segmentreihenfolge auf der Scheibe (für Nachbarfelder).</summary>
        private static readonly int[] BoardOrder = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5];

        //                                    Stufe:  1      2      3      4      5
        private static readonly double[] TripleHit = [0.04, 0.08, 0.15, 0.25, 0.40];
        private static readonly double[] DoubleHit = [0.05, 0.10, 0.18, 0.30, 0.45];
        private static readonly double[] SingleHit = [0.45, 0.60, 0.75, 0.85, 0.92];
        private static readonly double[] Neighbor  = [0.25, 0.20, 0.15, 0.10, 0.06];
        private static readonly double[] DoubleOut = [0.30, 0.25, 0.20, 0.15, 0.10]; // beim Double außerhalb der Wertung

        private readonly IRandomProvider _random;

        public SimpleBot(IRandomProvider random)
        {
            _random = random;
        }

        public Dart ChooseTarget(GameState state, int participantIndex) => state.CurrentLeg switch
        {
            X01LegState x01 => ChooseX01Target(state, x01, participantIndex),
            CricketLegState cricket => ChooseCricketTarget(cricket, participantIndex),
            AroundTheClockLegState clock => clock.GetTarget(participantIndex) == Dart.BullSegment
                ? Dart.OuterBull
                : Dart.S(clock.GetTarget(participantIndex)),
            Bobs27LegState bobs => bobs.GetTarget(participantIndex),
            SegmentTrainingLegState segment => segment.Target,
            _ => Dart.T(20)
        };

        /// <summary>Cricket: erst eigene offene Ziele (20 → Bull), dann punkten, wo ein Gegner noch offen ist.</summary>
        private static Dart ChooseCricketTarget(CricketLegState state, int participantIndex)
        {
            static Dart Aim(int target) => target == Dart.BullSegment ? Dart.Bullseye : Dart.T(target);

            foreach (var target in CricketLegState.Targets)
            {
                if (!state.IsClosed(participantIndex, target))
                {
                    return Aim(target);
                }
            }

            foreach (var target in CricketLegState.Targets)
            {
                if (Enumerable.Range(0, state.ParticipantCount).Any(i => i != participantIndex && !state.IsClosed(i, target)))
                {
                    return Aim(target);
                }
            }

            return Dart.T(20);
        }

        private static Dart ChooseX01Target(GameState state, X01LegState x01, int participantIndex)
        {
            if (state.Suggestions.Count > 0)
            {
                return state.Suggestions[0].Darts[0];
            }

            var remaining = x01.GetRemaining(participantIndex);
            if (remaining > 60)
            {
                return Dart.T(20);
            }

            // Kein Checkout möglich: Single so wählen, dass ein Double (gerader Rest bis 40) übrig bleibt.
            for (var segment = 20; segment >= 1; segment--)
            {
                var rest = remaining - segment;
                if (rest is >= 2 and <= 40 && rest % 2 == 0)
                {
                    return Dart.S(segment);
                }
            }

            return Dart.S(1);
        }

        public Dart Throw(Dart target, int level)
        {
            var i = Math.Clamp(level, MinLevel, MaxLevel) - 1;
            var r = _random.NextDouble();

            if (target.Segment == Dart.BullSegment)
            {
                // Bullseye/Outer Bull wie ein Double behandeln; daneben landet er irgendwo in den Singles.
                if (r < DoubleHit[i]) return target;
                if (r < DoubleHit[i] + 0.35) return Dart.OuterBull;
                return Dart.S(BoardOrder[_random.Next(BoardOrder.Length)]);
            }

            if (target.IsMiss)
            {
                return Dart.Miss;
            }

            var segment = target.Segment;
            switch (target.Multiplier)
            {
                case 3:
                    if (r < TripleHit[i]) return target;
                    if (r < TripleHit[i] + Neighbor[i]) return Dart.S(NeighborOf(segment));
                    return Dart.S(segment);

                case 2:
                    if (r < DoubleHit[i]) return target;
                    if (r < DoubleHit[i] + Neighbor[i]) return Dart.S(NeighborOf(segment));
                    if (r < DoubleHit[i] + Neighbor[i] + DoubleOut[i]) return Dart.Miss;
                    return Dart.S(segment);

                default:
                    if (r < SingleHit[i]) return target;
                    return Dart.S(NeighborOf(segment));
            }
        }

        private int NeighborOf(int segment)
        {
            var index = Array.IndexOf(BoardOrder, segment);
            var offset = _random.Next(2) == 0 ? -1 : 1;
            return BoardOrder[(index + offset + BoardOrder.Length) % BoardOrder.Length];
        }
    }
}
