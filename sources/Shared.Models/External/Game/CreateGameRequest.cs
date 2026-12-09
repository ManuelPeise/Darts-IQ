using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.External.Game
{
    public class CreateGameRequest
    {
        [Required]
        public GameModeEnum Mode { get; set; } = GameModeEnum.X01;

        /// <summary>Pflicht bei Mode = X01.</summary>
        public X01SettingsDto? X01 { get; set; }

        /// <summary>Teilnehmer in Wurfreihenfolge (1–8).</summary>
        [Required, MinLength(1), MaxLength(8)]
        public List<CreateParticipantRequest> Participants { get; set; } = [];

        /// <summary>Wer das erste Leg beginnt (frei gewählt oder Gewinner des Ausbullens).</summary>
        [Range(0, 7)]
        public int StartingParticipantIndex { get; set; }
    }

    public class X01SettingsDto
    {
        /// <summary>301, 501 oder 701.</summary>
        public int StartScore { get; set; } = 501;

        public X01OutModeEnum OutMode { get; set; } = X01OutModeEnum.Double;

        /// <summary>First to 3, 5, 7 oder 13 Legs.</summary>
        public int LegsToWin { get; set; } = 3;
    }

    public class CreateParticipantRequest
    {
        [Required]
        public ParticipantTypeEnum Type { get; set; }

        /// <summary>Bei Type = User: Benutzername eines aktiven Kontos.</summary>
        [StringLength(50)]
        public string? Username { get; set; }

        /// <summary>Bei Type = Guest: Anzeigename.</summary>
        [StringLength(50)]
        public string? GuestName { get; set; }

        /// <summary>Bei Type = Bot: Stärke 1–5.</summary>
        [Range(1, 5)]
        public int? BotLevel { get; set; }
    }
}
