using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Entities.Bot
{
    /// <summary>Entwicklungsgeschichte: was sich an einem eigenen Bot nach einem Spiel geändert hat.</summary>
    public class BotHistoryEntity : AEntityBase
    {
        public long BotId { get; set; }
        public BotEntity Bot { get; set; } = null!;

        /// <summary>Spiel, aus dem gelernt wurde (je Bot und Spiel nur einmal).</summary>
        public long GameId { get; set; }

        public bool Won { get; set; }

        /// <summary>Profilversion nach dem Lernen.</summary>
        public int ProfileVersion { get; set; }

        /// <summary>Geänderte Werte als JSON (Liste aus Merkmal, vorher, nachher).</summary>
        public string ChangesJson { get; set; } = "[]";

        [MaxLength(200)]
        public string? Summary { get; set; }
    }
}
