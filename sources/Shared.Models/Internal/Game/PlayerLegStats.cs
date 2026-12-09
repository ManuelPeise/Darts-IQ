namespace Shared.Models.Internal.Game
{
    /// <summary>Kennzahlen eines Teilnehmers in einem abgeschlossenen Leg.</summary>
    public sealed record PlayerLegStats
    {
        public required long ParticipantId { get; init; }
        public required int LegNumber { get; init; }
        public required bool Won { get; init; }

        public required int DartsThrown { get; init; }

        /// <summary>Gewertete Punkte (Bust-Aufnahmen zählen 0).</summary>
        public required int PointsScored { get; init; }

        public required int First9Darts { get; init; }
        public required int First9Points { get; init; }

        /// <summary>Darts, die bei einem mit einem Dart möglichen Finish geworfen wurden.</summary>
        public required int CheckoutAttempts { get; init; }
        public required int CheckoutHits { get; init; }

        /// <summary>Rest zu Beginn der gewinnenden Aufnahme (gecheckter Wert), sonst null.</summary>
        public int? CheckoutScore { get; init; }

        public required int Count180 { get; init; }

        /// <summary>Aufnahmen mit 140–179 Punkten.</summary>
        public required int Count140Plus { get; init; }

        /// <summary>Aufnahmen mit 100–139 Punkten.</summary>
        public required int Count100Plus { get; init; }

        public decimal ThreeDartAverage => DartsThrown == 0 ? 0 : Math.Round(PointsScored * 3m / DartsThrown, 2);
    }
}
