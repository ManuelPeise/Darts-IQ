using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.External.Device
{
    /// <summary>Kamera aus Sicht des Boards.</summary>
    public class SensorStatusDto
    {
        public bool IsPaired { get; set; }

        /// <summary>Wechselt bei jeder Kopplung.</summary>
        public long? SensorId { get; set; }
        public string? Name { get; set; }

        /// <summary>Kamera meldet sich regelmäßig.</summary>
        public bool IsOnline { get; set; }

        /// <summary>Nur gesetzt, solange die Kamera verbunden ist.</summary>
        public SensorStateEnum? State { get; set; }

        /// <summary>Ursache einer Störung.</summary>
        public string? Problem { get; set; }

        public DateTime? LastSeenAt { get; set; }
    }

    public class ClaimSensorRequest
    {
        [Required, StringLength(100)]
        public string Code { get; set; } = null!;

        /// <summary>Anzeigename am Board, z. B. das Handymodell.</summary>
        [Required, StringLength(50, MinimumLength = 2)]
        public string Name { get; set; } = null!;
    }

    /// <summary>Antwort beim Koppeln – das Sensor-Token gibt es nur hier im Klartext.</summary>
    public class ClaimSensorResponse
    {
        public long SensorId { get; set; }
        public string SensorToken { get; set; } = null!;

        /// <summary>Name des Boards.</summary>
        public string DeviceName { get; set; } = null!;
    }

    public class SensorTokenRequest
    {
        [Required, StringLength(200)]
        public string SensorToken { get; set; } = null!;
    }

    /// <summary>Kurzlebiges Zugangstoken für die Kamera (Claim sensor_id, Rolle Sensor).</summary>
    public class SensorAuthResponse
    {
        public string AccessToken { get; set; } = null!;
        public DateTime AccessTokenExpiresAt { get; set; }
        public string DeviceName { get; set; } = null!;
    }

    public class SensorHeartbeatRequest
    {
        [Required, EnumDataType(typeof(SensorStateEnum))]
        public SensorStateEnum? State { get; set; }

        [StringLength(200)]
        public string? Problem { get; set; }

        /// <summary>Korrekturen vom Board mitliefern (Trainingsdaten).</summary>
        public bool WantsCorrections { get; set; }

        /// <summary>Wert aus der letzten Antwort; beim ersten Mal leer (dann nur Korrekturen ab jetzt).</summary>
        public DateTime? CorrectionsCursor { get; set; }
    }

    public class SensorHeartbeatResponse
    {
        /// <summary>Name des Boards.</summary>
        public string DeviceName { get; set; } = null!;

        /// <summary>Am Board ist ein Spiel geöffnet.</summary>
        public bool IsGameOpen { get; set; }

        public IReadOnlyList<SensorCorrectionDto> Corrections { get; set; } = [];

        /// <summary>Bei der nächsten Meldung zurückschicken; leer, wenn keine Korrekturen gewünscht sind.</summary>
        public DateTime? CorrectionsCursor { get; set; }

        /// <summary>
        /// Am Board wurde „Scheibe ist leer“ gemeldet. Kommt in mehreren Antworten gleich vor; die App handelt je Kennung einmal.
        /// </summary>
        public Guid? EmptyBoardRequest { get; set; }
    }

    /// <summary>Am Board geprüfter oder korrigierter Dart der Kamera.</summary>
    public class SensorCorrectionDto
    {
        public Guid ThrowId { get; set; }
        public int Segment { get; set; }
        public int Multiplier { get; set; }

        /// <summary>„Kein Dart“.</summary>
        public bool IsRemoved { get; set; }

        /// <summary>Lage in mm (Normmaße), falls bekannt.</summary>
        public double? PositionXMm { get; set; }
        public double? PositionYMm { get; set; }
    }
}
