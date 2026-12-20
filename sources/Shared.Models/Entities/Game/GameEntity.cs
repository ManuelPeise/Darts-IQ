using System.ComponentModel.DataAnnotations;
using Shared.Models.Entities.Device;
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
        public GameKindEnum Kind { get; set; } = GameKindEnum.Match;
        public GameStatusEnum Status { get; set; } = GameStatusEnum.InProgress;

        /// <summary>Modus-spezifische Einstellungen als JSON (z. B. X01: Startwert, Checkout, First to).</summary>
        [MaxLength(2000)]
        public string SettingsJson { get; set; } = null!;

        /// <summary>Index des Teilnehmers, der das erste Leg beginnt.</summary>
        public int StartingParticipantIndex { get; set; }

        /// <summary>Concurrency-Token: erhöht sich bei jedem Wurf, Undo und Redo.</summary>
        public long Version { get; set; }

        /// <summary>Bis hier bestätigt (Darts gezogen, nur mit Kamera): kein Undo mehr.</summary>
        public long ConfirmedThroughSequence { get; set; }

        /// <summary>Ersteller (Benutzer) – leer bei Spielen, die ein Eingabegerät angelegt hat.</summary>
        public long? CreatedByUserId { get; set; }
        public UserEntity? CreatedByUser { get; set; }

        /// <summary>Eingabegerät, das das Spiel angelegt hat: gibt Gäste und Bots ein (und Spieler mit aktiver Sitzung).</summary>
        public long? CreatedByDeviceId { get; set; }
        public InputDeviceEntity? CreatedByDevice { get; set; }

        public long? WinnerParticipantId { get; set; }
        public DateTime? FinishedAt { get; set; }

        /// <summary>Regulär oder vorzeitig (Aufgabe, Zeitüberschreitung) beendet.</summary>
        public GameEndReasonEnum EndReason { get; set; } = GameEndReasonEnum.Regular;

        public ICollection<GameParticipantEntity> Participants { get; set; } = new List<GameParticipantEntity>();
        public ICollection<GameDartEntity> Darts { get; set; } = new List<GameDartEntity>();
    }
}
