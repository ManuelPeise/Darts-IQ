using System.ComponentModel.DataAnnotations;
using Shared.Enums;
using Shared.Models.Entities.Game;
using Shared.Models.Entities.User;

namespace Shared.Models.Entities.Online
{
    /// <summary>
    /// Ausgeschriebenes Online-Spiel (Warteraum). Sobald alle Plätze belegt sind, entsteht das eigentliche
    /// <see cref="GameEntity"/> (Kind = Online) und <see cref="GameId"/> wird gesetzt.
    /// </summary>
    public class OnlineMatchEntity : AEntityBase
    {
        public long HostUserId { get; set; }
        public UserEntity HostUser { get; set; } = null!;

        public GameModeEnum Mode { get; set; }

        /// <summary>Einstellungen wie beim Anlegen (JSON der Settings-DTOs).</summary>
        [MaxLength(2000)]
        public string SettingsJson { get; set; } = null!;

        /// <summary>In der offenen Lobby sichtbar.</summary>
        public bool IsPublic { get; set; }

        public OnlineStarterEnum Starter { get; set; }

        public OnlineMatchStatusEnum Status { get; set; } = OnlineMatchStatusEnum.Open;

        /// <summary>Plätze inkl. Gastgeber (zunächst immer 2).</summary>
        public int MaxPlayers { get; set; } = 2;

        public long? GameId { get; set; }
        public GameEntity? Game { get; set; }

        /// <summary>Concurrency-Token: verhindert, dass zwei Spieler gleichzeitig den letzten Platz bekommen.</summary>
        public long Version { get; set; }

        public ICollection<OnlineMatchPlayerEntity> Players { get; set; } = new List<OnlineMatchPlayerEntity>();
        public ICollection<GameInvitationEntity> Invitations { get; set; } = new List<GameInvitationEntity>();
    }
}
