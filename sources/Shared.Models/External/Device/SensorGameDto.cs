namespace Shared.Models.External.Device
{
    /// <summary>Am Board geöffnetes Spiel; <see cref="Game"/> ist leer, wenn keines offen ist.</summary>
    public class SensorGameResponse
    {
        public SensorGameDto? Game { get; set; }
    }

    /// <summary>Spielstand für die Anzeige der Kamera-App: fertig aufbereitet, die App rechnet nichts.</summary>
    public class SensorGameDto
    {
        public long GameId { get; set; }
        public long Version { get; set; }

        /// <summary>z. B. "501 · Leg 2 · First to 3".</summary>
        public string Title { get; set; } = null!;

        /// <summary>Von Hand gezählt: Darts der Kamera zählen nicht, angesagt wird am Board.</summary>
        public bool IsManual { get; set; }

        public bool IsFinished { get; set; }

        /// <summary>In Wurfreihenfolge.</summary>
        public IReadOnlyList<SensorPlayerDto> Players { get; set; } = [];

        /// <summary>Checkout-Weg für den Spieler am Zug, z. B. "T20 D20".</summary>
        public string? Checkout { get; set; }

        /// <summary>Laufende oder zuletzt geworfene Aufnahme.</summary>
        public SensorTurnDto? LastTurn { get; set; }
    }

    public class SensorPlayerDto
    {
        public string Name { get; set; } = null!;
        public int LegsWon { get; set; }

        /// <summary>Wichtigster Wert des Modus: Rest, Punkte oder aktuelles Ziel.</summary>
        public string Value { get; set; } = "";

        public bool IsCurrent { get; set; }
        public bool IsWinner { get; set; }
    }

    public class SensorTurnDto
    {
        public string PlayerName { get; set; } = null!;
        public bool IsBot { get; set; }
        public int Points { get; set; }
        public bool IsBust { get; set; }
        public IReadOnlyList<SensorDartDto> Darts { get; set; } = [];
    }

    public class SensorDartDto
    {
        public string Label { get; set; } = null!;
        public int Segment { get; set; }
        public int Multiplier { get; set; }
    }
}
