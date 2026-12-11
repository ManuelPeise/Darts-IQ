using System.ComponentModel.DataAnnotations;
using Shared.Models.Entities.User;

namespace Shared.Models.Entities.Device
{
    /// <summary>
    /// Registriertes Eingabegerät (z. B. Tablet am Board). Läuft ohne Benutzeranmeldung im Board-Modus;
    /// Spieler verbinden sich per QR-Code (Sitzung) und das Gerät darf dann für sie Darts eingeben.
    /// </summary>
    public class InputDeviceEntity : AEntityBase
    {
        [MaxLength(50)]
        public string Name { get; set; } = null!;

        /// <summary>Mitglied, das das Gerät eingerichtet hat (umbenennen, sperren, löschen).</summary>
        public long OwnerUserId { get; set; }
        public UserEntity OwnerUser { get; set; } = null!;

        /// <summary>SHA256-Hash des langlebigen Geräte-Tokens (Klartext nur einmal bei der Registrierung).</summary>
        [MaxLength(64)]
        public string TokenHash { get; set; } = null!;

        public bool IsBlocked { get; set; }

        public DateTime? LastSeenAt { get; set; }

        public ICollection<InputDeviceSessionEntity> Sessions { get; set; } = new List<InputDeviceSessionEntity>();
    }
}
