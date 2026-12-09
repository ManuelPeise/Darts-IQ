using System.ComponentModel.DataAnnotations;
using Shared.Enums;
using Shared.Models.Entities.User;

namespace Shared.Models.Entities.Game
{
    /// <summary>
    /// Ein Spiel. Der Spielstand wird nicht gespeichert, sondern aus den Darts berechnet (Throw-Engine).
    /// </summary>
    public class GameEntity : AEntityBase
    {
        public GameModeEnum Mode { get; set; }
        public GameKindEnum Kind { get; set; } = GameKindEnum.Local;
        public GameStatusEnum Status { get; set; } = GameStatusEnum.InProgress;

        /// <summary>Modus-spezifische Einstellungen als JSON (z. B. X01: Startwert, Checkout, First to).</summary>
        [MaxLength(2000)]
        public string SettingsJson { get; set; } = null!;

        /// <summary>Index des Teilnehmers, der das erste Leg beginnt.</summary>
        public int StartingParticipantIndex { get; set; }

        /// <summary>Concurrency-Token: erhöht sich bei jedem Wurf, Undo und Redo.</summary>
        public long Version { get; set; }

        public long CreatedByUserId { get; set; }
        public UserEntity CreatedByUser { get; set; } = null!;

        public long? WinnerParticipantId { get; set; }
        public DateTime? FinishedAt { get; set; }

        /// <summary>Regulär oder vorzeitig (Aufgabe, Zeitüberschreitung) beendet.</summary>
        public GameEndReasonEnum EndReason { get; set; } = GameEndReasonEnum.Regular;

        public ICollection<GameParticipantEntity> Participants { get; set; } = new List<GameParticipantEntity>();
        public ICollection<GameDartEntity> Darts { get; set; } = new List<GameDartEntity>();
    }
}
