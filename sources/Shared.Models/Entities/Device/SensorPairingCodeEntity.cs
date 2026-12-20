using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Entities.Device
{
    /// <summary>
    /// Kurzlebiger, einmaliger Code zum Koppeln einer Kamera. Bewusst getrennt von <see cref="DevicePairingCodeEntity"/>:
    /// Ein Spielercode darf nie eine Kamera koppeln und umgekehrt.
    /// </summary>
    public class SensorPairingCodeEntity : AEntityBase
    {
        public long DeviceId { get; set; }
        public InputDeviceEntity Device { get; set; } = null!;

        [MaxLength(64)]
        public string CodeHash { get; set; } = null!;

        public DateTime ExpiresAt { get; set; }
        public DateTime? UsedAt { get; set; }
    }
}
