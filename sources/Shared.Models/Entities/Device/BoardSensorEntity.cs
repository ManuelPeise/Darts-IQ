using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Entities.Device
{
    /// <summary>
    /// Kamera (App DartMetrics-Vision), die Darts für ein Board erkennt. Höchstens eine je Board;
    /// neu koppeln ersetzt den Datensatz, damit Tokens der alten Kamera sofort ungültig sind.
    /// </summary>
    public class BoardSensorEntity : AEntityBase
    {
        public long DeviceId { get; set; }
        public InputDeviceEntity Device { get; set; } = null!;

        [MaxLength(50)]
        public string Name { get; set; } = null!;

        /// <summary>SHA256-Hash des langlebigen Sensor-Tokens (Klartext nur einmal beim Koppeln).</summary>
        [MaxLength(64)]
        public string TokenHash { get; set; } = null!;

        /// <summary>Letzte Anmeldung. Der laufende Zustand liegt im Speicher (ISensorStatusTracker).</summary>
        public DateTime? LastSeenAt { get; set; }
    }
}
