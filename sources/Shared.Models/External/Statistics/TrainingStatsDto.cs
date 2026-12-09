namespace Shared.Models.External.Statistics
{
    public class TrainingStatsDto
    {
        public Bobs27StatsDto Bobs27 { get; set; } = new();
        public AroundTheClockStatsDto AroundTheClock { get; set; } = new();
        public IReadOnlyList<SegmentTrainingStatsDto> SegmentTraining { get; set; } = [];
        public CricketStatsDto Cricket { get; set; } = new();
    }

    public class Bobs27StatsDto
    {
        public int Games { get; set; }
        public int? BestScore { get; set; }
        public decimal? AverageScore { get; set; }

        /// <summary>Spiele, in denen alle Ziele bis Bull geschafft wurden.</summary>
        public int Completed { get; set; }
    }

    public class AroundTheClockStatsDto
    {
        public int Games { get; set; }

        /// <summary>Spiele, in denen der Spieler Bull erreicht hat.</summary>
        public int Completed { get; set; }

        /// <summary>Wenigste Darts bis Bull.</summary>
        public int? BestDarts { get; set; }

        public decimal? AverageDarts { get; set; }
    }

    public class SegmentTrainingStatsDto
    {
        /// <summary>Zielfeld, z. B. "D16".</summary>
        public string Target { get; set; } = null!;

        public int Sessions { get; set; }
        public int Darts { get; set; }
        public int Hits { get; set; }
        public decimal HitRate { get; set; }
        public decimal BestSessionHitRate { get; set; }
    }

    public class CricketStatsDto
    {
        public int LegsPlayed { get; set; }
        public int LegsWon { get; set; }

        /// <summary>Marks pro Runde (3 Darts).</summary>
        public decimal MarksPerRound { get; set; }
    }
}
