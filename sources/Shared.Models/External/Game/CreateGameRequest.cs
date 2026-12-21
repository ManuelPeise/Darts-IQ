using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.External.Game
{
    public class CreateGameRequest
    {
        [Required]
        public GameModeEnum Mode { get; set; } = GameModeEnum.X01;

        /// <summary>
        /// Bereich: Match = "Spielen" (X01, Cricket, Around the Clock) oder Training (X01, Around the Clock, Bob's 27, Segment-Training).
        /// Leer = aus dem Modus abgeleitet (Trainingsmodi → Training, sonst Match).
        /// Teilnehmer: man selbst, Gäste und Bots – Mitspieler mit Konto kommen per Einladung/Lobby (/api/Online).
        /// </summary>
        public GameKindEnum? Kind { get; set; }

        /// <summary>Pflicht bei Mode = X01.</summary>
        public X01SettingsDto? X01 { get; set; }

        /// <summary>Pflicht bei Mode = Cricket.</summary>
        public CricketSettingsDto? Cricket { get; set; }

        /// <summary>Pflicht bei Mode = SegmentTraining. Around the Clock und Bob's 27 haben keine Einstellungen.</summary>
        public SegmentTrainingSettingsDto? SegmentTraining { get; set; }

        /// <summary>Teilnehmer in Wurfreihenfolge (1–8).</summary>
        [Required, MinLength(1), MaxLength(8)]
        public List<CreateParticipantRequest> Participants { get; set; } = [];

        /// <summary>Wer das erste Leg beginnt (frei gewählt oder Gewinner des Ausbullens).</summary>
        [Range(0, 7)]
        public int StartingParticipantIndex { get; set; }

        /// <summary>Automatic nur am Board mit gekoppelter Kamera.</summary>
        [EnumDataType(typeof(GameInputModeEnum))]
        public GameInputModeEnum InputMode { get; set; } = GameInputModeEnum.Manual;

        /// <summary>Nur bei Automatic: welche Darts das Board nach dem Ziehen prüfen lässt.</summary>
        [EnumDataType(typeof(DetectionReviewEnum))]
        public DetectionReviewEnum DetectionReview { get; set; } = DetectionReviewEnum.All;
    }

    public class X01SettingsDto
    {
        /// <summary>301, 501 oder 701.</summary>
        public int StartScore { get; set; } = 501;

        public X01OutModeEnum OutMode { get; set; } = X01OutModeEnum.Double;

        /// <summary>First to 3, 5, 7 oder 13 Legs.</summary>
        public int LegsToWin { get; set; } = 3;
    }

    public class CricketSettingsDto
    {
        /// <summary>First to 3, 5, 7 oder 13 Legs.</summary>
        public int LegsToWin { get; set; } = 3;
    }

    public class SegmentTrainingSettingsDto
    {
        /// <summary>Zielsegment: 1–20 oder 25 (Bull).</summary>
        public int TargetSegment { get; set; } = 16;

        /// <summary>1 = Single, 2 = Double, 3 = Triple (Bull: 1 = Outer, 2 = Bullseye).</summary>
        public int TargetMultiplier { get; set; } = 2;

        /// <summary>Vielfaches von 3, max. 300.</summary>
        public int DartCount { get; set; } = 30;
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
        /// <summary>Alte Stufen-Bots (1–5). Neue Spiele wählen einen Bot über <see cref="BotKey"/>.</summary>
        [Range(1, 5)]
        public int? BotLevel { get; set; }

        /// <summary>Bot aus dem Katalog, z. B. "professional".</summary>
        [StringLength(50)]
        public string? BotKey { get; set; }

        /// <summary>Eigener Bot (nur Mitglieder, eigene Bots).</summary>
        public long? BotId { get; set; }
    }
}
