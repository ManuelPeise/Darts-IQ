using Shared.Enums;

namespace Shared.Models.External.Game
{
    public class GameStateDto
    {
        public long GameId { get; set; }
        public GameModeEnum Mode { get; set; }
        public GameStatusEnum Status { get; set; }

        /// <summary>Für ExpectedVersion bei Wurf/Undo/Redo.</summary>
        public long Version { get; set; }

        public X01SettingsDto? X01 { get; set; }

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
        public int LegsWon { get; set; }

        /// <summary>X01: Restpunkte im aktuellen Leg.</summary>
        public int? Remaining { get; set; }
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
