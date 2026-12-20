namespace Shared.Models.External.Statistics
{
    /// <summary>
    /// Checkout-Auswertung aus abgeschlossenen X01-Legs mit Double Out. Versuch = Dart bei einem Rest,
    /// den ein Doppel (oder Bull) direkt schließt.
    /// </summary>
    public class CheckoutStatsDto
    {
        public CheckoutRateDto Total { get; set; } = new();

        /// <summary>Versuche mit dem ersten, zweiten und dritten Dart der Aufnahme.</summary>
        public IReadOnlyList<CheckoutRateDto> ByDart { get; set; } = [];

        /// <summary>Ein Gegner hätte in seiner nächsten Aufnahme selbst ausmachen können. Nur Spiele mit Gegner.</summary>
        public CheckoutRateDto UnderPressure { get; set; } = new();

        /// <summary>Kein Gegner stand auf einem Finish. Nur Spiele mit Gegner.</summary>
        public CheckoutRateDto WithoutPressure { get; set; } = new();

        /// <summary>Verlorene Legs gegen Gegner.</summary>
        public int LegsLost { get; set; }

        /// <summary>Davon mit mindestens einem eigenen Versuch auf ein Doppel.</summary>
        public int LegsLostWithChance { get; set; }

        /// <summary>Je Doppel, nach Versuchen absteigend.</summary>
        public IReadOnlyList<CheckoutDoubleDto> Doubles { get; set; } = [];
    }

    public class CheckoutRateDto
    {
        public int Attempts { get; set; }
        public int Hits { get; set; }
        public decimal HitRate { get; set; }
    }

    public class CheckoutDoubleDto : CheckoutRateDto
    {
        /// <summary>1–20 oder 25 (Bull).</summary>
        public int Segment { get; set; }

        /// <summary>z. B. "D16", "Bull".</summary>
        public string Label { get; set; } = null!;

        /// <summary>Fehlwürfe ins selbe Segment, also zu weit innen (bei Bull: Outer Bull).</summary>
        public int MissedInside { get; set; }

        /// <summary>Fehlwürfe neben die Scheibe.</summary>
        public int MissedOutside { get; set; }

        /// <summary>Fehlwürfe in ein anderes Segment.</summary>
        public int MissedOther { get; set; }

        /// <summary>Typische Abweichung; leer ohne genügend genaue Lagen und bei Bull.</summary>
        public CheckoutDeviationDto? Deviation { get; set; }

        /// <summary>Genaue Lagen der Versuche, soweit von der Kamera bekannt.</summary>
        public IReadOnlyList<CheckoutPointDto> Points { get; set; } = [];
    }

    /// <summary>Median der Abweichung von der Mitte des Doppels in mm.</summary>
    public class CheckoutDeviationDto
    {
        public int Darts { get; set; }

        /// <summary>Positiv = zu weit außen, negativ = zu weit innen.</summary>
        public double OutwardMm { get; set; }

        /// <summary>Positiv = im Uhrzeigersinn daneben.</summary>
        public double ClockwiseMm { get; set; }
    }

    /// <summary>Lage in mm (Normmaße), Ursprung Bullseye, y nach oben.</summary>
    public class CheckoutPointDto
    {
        public double X { get; set; }
        public double Y { get; set; }
        public bool IsHit { get; set; }
    }
}
