using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.Entities.Game
{
    /// <summary>
    /// Ansage des Callers. Entsteht im Backend und gehört fest zu einem Sprecher, damit nie zwei dasselbe sagen;
    /// die Clients sprechen nur den fertigen Text.
    /// </summary>
    public class GameAnnouncementEntity : AEntityBase
    {
        public long GameId { get; set; }
        public GameEntity Game { get; set; } = null!;

        /// <summary>Fortlaufend je Spiel (1, 2, 3, …). Eindeutig je Spiel.</summary>
        public int Sequence { get; set; }

        /// <summary>Wievielte abgeschlossene Aufnahme des Spiels; 0 = Spielstart.</summary>
        public int TurnNumber { get; set; }

        public AnnouncementKindEnum Kind { get; set; }

        /// <summary>Englisch, fertig zum Sprechen.</summary>
        [MaxLength(200)]
        public string Text { get; set; } = null!;

        /// <summary>Eingabeart beim Entstehen: Manual = Browser, Automatic = Kamera-App.</summary>
        public GameInputModeEnum Speaker { get; set; }
    }
}
