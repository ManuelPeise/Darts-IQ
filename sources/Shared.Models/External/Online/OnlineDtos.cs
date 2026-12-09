using System.ComponentModel.DataAnnotations;
using Shared.Enums;
using Shared.Models.External.Game;

namespace Shared.Models.External.Online
{
    /// <summary>Online-Spiel ausschreiben: per Einladung (InviteUsername) und/oder öffentlich in der Lobby.</summary>
    public class CreateOnlineMatchRequest
    {
        /// <summary>X01, Cricket oder AroundTheClock.</summary>
        [Required]
        public GameModeEnum Mode { get; set; } = GameModeEnum.X01;

        public X01SettingsDto? X01 { get; set; }
        public CricketSettingsDto? Cricket { get; set; }

        public bool IsPublic { get; set; }

        /// <summary>Benutzername des Eingeladenen (optional, wenn öffentlich).</summary>
        [StringLength(50)]
        public string? InviteUsername { get; set; }

        public OnlineStarterEnum Starter { get; set; } = OnlineStarterEnum.Random;
    }

    public class OnlinePlayerDto
    {
        public long UserId { get; set; }
        public string Username { get; set; } = null!;
    }

    public class OnlineMatchDto
    {
        public long MatchId { get; set; }
        public GameModeEnum Mode { get; set; }
        public X01SettingsDto? X01 { get; set; }
        public CricketSettingsDto? Cricket { get; set; }
        public bool IsPublic { get; set; }
        public OnlineStarterEnum Starter { get; set; }
        public OnlineMatchStatusEnum Status { get; set; }
        public int MaxPlayers { get; set; }
        public OnlinePlayerDto Host { get; set; } = null!;
        public IReadOnlyList<OnlinePlayerDto> Players { get; set; } = [];

        /// <summary>Offene Einladungen dieses Spiels (nur für den Gastgeber gefüllt).</summary>
        public IReadOnlyList<OnlinePlayerDto> InvitedPlayers { get; set; } = [];

        /// <summary>Gesetzt, sobald das Spiel gestartet ist → Client wechselt zu /game/{GameId}.</summary>
        public long? GameId { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    public class InvitationDto
    {
        public long InvitationId { get; set; }
        public long MatchId { get; set; }
        public OnlinePlayerDto From { get; set; } = null!;
        public GameModeEnum Mode { get; set; }
        public X01SettingsDto? X01 { get; set; }
        public CricketSettingsDto? Cricket { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
    }

    /// <summary>Alles für den Online-Bereich auf einen Blick.</summary>
    public class OnlineOverviewDto
    {
        /// <summary>Eigene ausgeschriebene Spiele, die noch auf Mitspieler warten.</summary>
        public IReadOnlyList<OnlineMatchDto> WaitingMatches { get; set; } = [];

        /// <summary>Offene Einladungen an mich.</summary>
        public IReadOnlyList<InvitationDto> Invitations { get; set; } = [];

        /// <summary>Laufende Online-Spiele mit mir.</summary>
        public IReadOnlyList<OnlineActiveGameDto> ActiveGames { get; set; } = [];
    }

    public class OnlineActiveGameDto
    {
        public long GameId { get; set; }
        public GameModeEnum Mode { get; set; }
        public IReadOnlyList<string> Participants { get; set; } = [];

        /// <summary>Ich bin am Zug.</summary>
        public bool IsMyTurn { get; set; }

        public DateTime StartedAt { get; set; }
    }
}
