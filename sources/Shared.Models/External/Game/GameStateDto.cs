using Shared.Enums;

namespace Shared.Models.External.Game
{
    public class GameStateDto
    {
        public long GameId { get; set; }
        public GameModeEnum Mode { get; set; }

        public GameKindEnum Kind { get; set; }

        /// <summary>Ersteller: gibt die Darts von Gästen und Bots ein (Spieler mit Konto nur ihre eigenen).</summary>
        public long? CreatedByUserId { get; set; }

        /// <summary>Am Eingabegerät angelegt: das Gerät gibt Gäste, Bots und verbundene Spieler ein.</summary>
        public long? CreatedByDeviceId { get; set; }

        /// <summary>Regulär oder vorzeitig (Aufgabe, Zeitüberschreitung) beendet.</summary>
        public GameEndReasonEnum EndReason { get; set; }
        public GameStatusEnum Status { get; set; }

        /// <summary>Für ExpectedVersion bei Wurf/Undo/Redo.</summary>
        public long Version { get; set; }

        /// <summary>Automatic: Kamera zählt und die App sagt an.</summary>
        public GameInputModeEnum InputMode { get; set; }

        /// <summary>Kamera-Spiel: welche Darts nach dem Ziehen geprüft werden.</summary>
        public DetectionReviewEnum DetectionReview { get; set; }

        /// <summary>Nummer der letzten Ansage; bei Änderung neue Ansagen abholen.</summary>
        public int AnnouncementCount { get; set; }

        public X01SettingsDto? X01 { get; set; }
        public CricketSettingsDto? Cricket { get; set; }
        public SegmentTrainingSettingsDto? SegmentTraining { get; set; }

        public IReadOnlyList<ParticipantStateDto> Participants { get; set; } = [];

        public int CurrentLegNumber { get; set; }
        public long? CurrentParticipantId { get; set; }
        public int DartsInCurrentTurn { get; set; }

        /// <summary>Checkout-Vorschläge für den Spieler am Zug, z. B. "T20 T20 Bull".</summary>
        public IReadOnlyList<string> Suggestions { get; set; } = [];

        public long? WinnerParticipantId { get; set; }
        public bool CanUndo { get; set; }
        public bool CanRedo { get; set; }

        /// <summary>true, wenn ein Bot am Zug ist – Client ruft dann BotThrow auf.</summary>
        public bool IsBotTurn { get; set; }

        public IReadOnlyList<LegDto> Legs { get; set; } = [];

        public DateTime StartedAt { get; set; }
        public DateTime? FinishedAt { get; set; }
    }

    public class ParticipantStateDto
    {
        public long Id { get; set; }
        public string Name { get; set; } = null!;
        public ParticipantTypeEnum Type { get; set; }
        public long? UserId { get; set; }
        public int? BotLevel { get; set; }
        public string? BotKey { get; set; }
        public int LegsWon { get; set; }

        /// <summary>X01: Restpunkte im aktuellen Leg.</summary>
        public int? Remaining { get; set; }

        /// <summary>Cricket: Punkte · Bob's 27: Stand · Segment-Training: Treffer.</summary>
        public int? Score { get; set; }

        /// <summary>Around the Clock / Bob's 27: aktuelles Ziel, z. B. "7", "D12", "Bull".</summary>
        public string? Target { get; set; }

        /// <summary>Around the Clock / Bob's 27: Anzahl geschaffter Ziele.</summary>
        public int? Progress { get; set; }

        /// <summary>Cricket: Marks (0–3) je Ziel ("20" … "15", "Bull").</summary>
        public IReadOnlyDictionary<string, int>? CricketMarks { get; set; }

        /// <summary>Segment-Training: verbleibende Darts.</summary>
        public int? DartsRemaining { get; set; }

        /// <summary>Segment-Training: Trefferquote in Prozent.</summary>
        public decimal? HitRate { get; set; }

        /// <summary>Im aktuellen Leg fertig (Trainingsmodi).</summary>
        public bool IsFinished { get; set; }
    }

    public class LegDto
    {
        public int LegNumber { get; set; }
        public long StarterParticipantId { get; set; }
        public long? WinnerParticipantId { get; set; }
        public IReadOnlyList<TurnDto> Turns { get; set; } = [];
    }

    public class TurnDto
    {
        public long ParticipantId { get; set; }
        public int TurnNumber { get; set; }
        public IReadOnlyList<DartDto> Darts { get; set; } = [];
        public int Points { get; set; }
        public bool IsBust { get; set; }
        public bool IsComplete { get; set; }
    }

    public class DartDto
    {
        public int Segment { get; set; }
        public int Multiplier { get; set; }

        /// <summary>z. B. "T20", "D16", "Bull", "Miss".</summary>
        public string Label { get; set; } = null!;

        public int Score { get; set; }
    }
}
