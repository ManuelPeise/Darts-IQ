using System.ComponentModel.DataAnnotations;
using Shared.Enums;
using Shared.Models.Entities.Bot;
using Shared.Models.Entities.User;

namespace Shared.Models.Entities.Game
{
    public class GameParticipantEntity : AEntityBase
    {
        public long GameId { get; set; }
        public GameEntity Game { get; set; } = null!;

        /// <summary>Wurfreihenfolge (0, 1, 2, …).</summary>
        public int Order { get; set; }

        public ParticipantTypeEnum Type { get; set; }

        public long? UserId { get; set; }
        public UserEntity? User { get; set; }

        [MaxLength(50)]
        public string? GuestName { get; set; }

        /// <summary>Stärke 1–5 bei Bots (bei Bots mit Profil die vergleichbare Stärke).</summary>
        public int? BotLevel { get; set; }

        /// <summary>Schlüssel des Bots (System-Bot, z. B. "professional"); null bei alten Stufen-Bots.</summary>
        [MaxLength(50)]
        public string? BotKey { get; set; }

        [MaxLength(50)]
        public string? BotName { get; set; }

        /// <summary>Eigener Bot (null bei System- und Stufen-Bots oder wenn der Bot gelöscht wurde).</summary>
        public long? BotId { get; set; }
        public BotEntity? Bot { get; set; }

        /// <summary>Profil-Schnappschuss beim Anlegen des Spiels (JSON, siehe BotProfileJson).</summary>
        public string? BotProfileJson { get; set; }
    }
}
