using System.ComponentModel.DataAnnotations;
using Shared.Enums;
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

        /// <summary>Stärke 1–5 bei Bots.</summary>
        public int? BotLevel { get; set; }
    }
}
