namespace Shared.Models.External.Statistics
{
    public class X01SummaryDto
    {
        public long UserId { get; set; }

        public int MatchesPlayed { get; set; }
        public int MatchesWon { get; set; }
        public int LegsPlayed { get; set; }
        public int LegsWon { get; set; }

        public int DartsThrown { get; set; }
        public decimal ThreeDartAverage { get; set; }
        public decimal First9Average { get; set; }

        /// <summary>3-Dart-Average der letzten 10 Legs; leer, solange es nicht mehr Legs gibt.</summary>
        public decimal? RecentAverage { get; set; }

        public int CheckoutAttempts { get; set; }
        public int CheckoutHits { get; set; }

        /// <summary>Checkout-Quote in Prozent. Versuche, Treffer und Quote zählen nur Spiele mit Double Out.</summary>
        public decimal CheckoutRate { get; set; }

        public int? HighestFinish { get; set; }

        /// <summary>Wenigste Darts in einem gewonnenen Leg.</summary>
        public int? BestLegDarts { get; set; }

        public decimal? BestLegAverage { get; set; }

        public int Count180 { get; set; }
        public int Count140Plus { get; set; }
        public int Count100Plus { get; set; }
    }

    /// <summary>Dieselben Kennzahlen für alle Spiele und getrennt nach Bereich.</summary>
    public class X01OverviewDto
    {
        public X01SummaryDto Total { get; set; } = new();
        public X01SummaryDto Training { get; set; } = new();
        public X01SummaryDto Match { get; set; } = new();
    }

    public class TrendPointDto
    {
        /// <summary>Beginn des Zeitraums (Tag, Montag der Woche oder Monatserster).</summary>
        public DateTime PeriodStart { get; set; }

        public int Legs { get; set; }
        public decimal ThreeDartAverage { get; set; }
        public decimal First9Average { get; set; }
        public decimal CheckoutRate { get; set; }
    }
}
