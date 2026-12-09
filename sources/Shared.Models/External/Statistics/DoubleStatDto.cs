namespace Shared.Models.External.Statistics
{
    /// <summary>Checkout-Versuche auf ein bestimmtes Double (X01 Double-Out).</summary>
    public class DoubleStatDto
    {
        /// <summary>z. B. "D16", "Bull".</summary>
        public string Double { get; set; } = null!;

        public int Attempts { get; set; }
        public int Hits { get; set; }
        public decimal HitRate { get; set; }
    }

    public class HeatmapDto
    {
        public int TotalDarts { get; set; }
        public int Misses { get; set; }

        /// <summary>Getroffene Felder, nach Häufigkeit absteigend.</summary>
        public IReadOnlyList<HeatmapCellDto> Cells { get; set; } = [];
    }

    public class HeatmapCellDto
    {
        public int Segment { get; set; }
        public int Multiplier { get; set; }
        public string Label { get; set; } = null!;
        public int Count { get; set; }

        /// <summary>Anteil an allen Darts in Prozent.</summary>
        public decimal Percent { get; set; }
    }
}
