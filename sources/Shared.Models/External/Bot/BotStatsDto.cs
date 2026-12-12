namespace Shared.Models.External.Bot
{
    /// <summary>Statistik eines eigenen Bots aus seinen letzten beendeten X01-Spielen.</summary>
    public class BotStatsDto
    {
        public int Games { get; set; }
        public int Wins { get; set; }
        public int LegsPlayed { get; set; }
        public int LegsWon { get; set; }

        /// <summary>3-Dart-Average.</summary>
        public double? Average { get; set; }

        /// <summary>Trefferquote auf das Double in Prozent.</summary>
        public double? DoubleRate { get; set; }

        public int Count180 { get; set; }
        public int Count140Plus { get; set; }
        public int? HighestCheckout { get; set; }
    }
}
