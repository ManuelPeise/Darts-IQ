namespace Shared.Models.Internal.Device
{
    public class DeviceSettings
    {
        public const string SectionName = "Device";

        /// <summary>
        /// Link im QR-Code am Board (Frontend-Seite /pair). {code} wird durch den Kopplungscode ersetzt.
        /// Leer: Der Client verwendet die Adresse, unter der das Board geöffnet ist.
        /// </summary>
        public string? PairingUrl { get; set; }
    }
}
