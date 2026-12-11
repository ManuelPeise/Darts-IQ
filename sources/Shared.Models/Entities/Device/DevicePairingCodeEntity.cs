using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Entities.Device
{
    /// <summary>Kurzlebiger, einmaliger Kopplungscode (QR-Code am Gerät).</summary>
    public class DevicePairingCodeEntity : AEntityBase
    {
        public long DeviceId { get; set; }
        public InputDeviceEntity Device { get; set; } = null!;

        [MaxLength(64)]
        public string CodeHash { get; set; } = null!;

        public DateTime ExpiresAt { get; set; }
        public DateTime? UsedAt { get; set; }
    }
}
