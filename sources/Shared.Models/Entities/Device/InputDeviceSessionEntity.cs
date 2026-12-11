using Shared.Models.Entities.User;

namespace Shared.Models.Entities.Device
{
    /// <summary>Spieler ist mit einem Eingabegerät verbunden. Aktiv, solange nicht beendet und nicht zu lange ohne Aktivität.</summary>
    public class InputDeviceSessionEntity : AEntityBase
    {
        public long DeviceId { get; set; }
        public InputDeviceEntity Device { get; set; } = null!;

        public long UserId { get; set; }
        public UserEntity User { get; set; } = null!;

        public DateTime StartedAt { get; set; }
        public DateTime LastActivityAt { get; set; }
        public DateTime? EndedAt { get; set; }

        public bool IsActiveAt(DateTime now, TimeSpan idleTimeout) => EndedAt == null && LastActivityAt > now - idleTimeout;
    }
}
