namespace Shared.Models.External.Statistics
{
    /// <summary>Auswertung der einzelnen Aufnahmen aus abgeschlossenen X01-Legs.</summary>
    public class X01DetailsDto
    {
        /// <summary>Alle Aufnahmen einschließlich Busts.</summary>
        public int Visits { get; set; }

        public int Busts { get; set; }

        /// <summary>Anteil der Busts an allen Aufnahmen in Prozent.</summary>
        public decimal BustRate { get; set; }

        /// <summary>Aufnahmen ohne Busts nach Punkten, aufsteigend.</summary>
        public IReadOnlyList<VisitScoreDto> Scores { get; set; } = [];

        /// <summary>Punkte je Dart für den ersten, zweiten und dritten Dart einer Aufnahme (ohne Busts).</summary>
        public IReadOnlyList<decimal> DartAverages { get; set; } = [];

        /// <summary>Checkouts nach Restpunkten zu Beginn der Aufnahme (nur Double Out).</summary>
        public IReadOnlyList<CheckoutRangeDto> Checkouts { get; set; } = [];

        /// <summary>Legs mit eigenem Anwurf. Nur Spiele mit Gegner.</summary>
        public int LegsStarted { get; set; }
        public int LegsStartedWon { get; set; }

        /// <summary>Legs mit Anwurf des Gegners.</summary>
        public int LegsReceived { get; set; }
        public int LegsReceivedWon { get; set; }
    }

    public class VisitScoreDto
    {
        public int From { get; set; }
        public int To { get; set; }
        public int Count { get; set; }

        /// <summary>Anteil an den Aufnahmen ohne Busts in Prozent.</summary>
        public decimal Percent { get; set; }
    }

    public class CheckoutRangeDto
    {
        public int From { get; set; }
        public int To { get; set; }

        /// <summary>Aufnahmen, die mit einem Finish hätten enden können.</summary>
        public int Chances { get; set; }

        public int Hits { get; set; }
        public decimal HitRate { get; set; }
    }
}
