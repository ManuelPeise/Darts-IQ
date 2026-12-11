using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Device
{
    public class RegisterDeviceRequest
    {
        [Required, StringLength(50, MinimumLength = 2)]
        public string Name { get; set; } = null!;
    }

    /// <summary>Antwort der Registrierung – das Geräte-Token gibt es nur hier im Klartext.</summary>
    public class RegisterDeviceResponse
    {
        public long DeviceId { get; set; }
        public string Name { get; set; } = null!;
        public string DeviceToken { get; set; } = null!;
    }

    public class DeviceTokenRequest
    {
        [Required, StringLength(200)]
        public string DeviceToken { get; set; } = null!;
    }

    /// <summary>Kurzlebiges Zugangstoken für das Gerät (wie das Benutzer-JWT, aber mit Claim device_id).</summary>
    public class DeviceAuthResponse
    {
        public string AccessToken { get; set; } = null!;
        public DateTime AccessTokenExpiresAt { get; set; }
        public long DeviceId { get; set; }
        public string Name { get; set; } = null!;
    }

    public class RenameDeviceRequest
    {
        [Required, StringLength(50, MinimumLength = 2)]
        public string Name { get; set; } = null!;
    }

    public class InputDeviceDto
    {
        public long DeviceId { get; set; }
        public string Name { get; set; } = null!;
        public bool IsBlocked { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastSeenAt { get; set; }
        public int ActivePlayers { get; set; }
    }

    public class PairingCodeDto
    {
        public string Code { get; set; } = null!;
        public DateTime ExpiresAt { get; set; }

        /// <summary>Fertiger Link für den QR-Code (aus der Konfiguration); null = Client bildet ihn selbst.</summary>
        public string? PairUrl { get; set; }
    }

    public class PairRequest
    {
        [Required, StringLength(100)]
        public string Code { get; set; } = null!;
    }

    /// <summary>Verbundener Spieler – aus Sicht des Geräts oder des Spielers.</summary>
    public class DeviceSessionDto
    {
        public long DeviceId { get; set; }
        public string DeviceName { get; set; } = null!;
        public long UserId { get; set; }
        public string Username { get; set; } = null!;
        public string? DisplayName { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime LastActivityAt { get; set; }
    }
}
