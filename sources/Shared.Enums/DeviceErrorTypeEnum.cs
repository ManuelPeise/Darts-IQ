namespace Shared.Enums
{
    public enum DeviceErrorTypeEnum
    {
        DeviceNotFound,

        /// <summary>Geräte-Token unbekannt oder Gerät gesperrt.</summary>
        InvalidDeviceToken,

        /// <summary>Kopplungscode unbekannt, abgelaufen oder schon benutzt.</summary>
        InvalidPairingCode,

        InvalidSetup,

        /// <summary>Aufnahme ist bestätigt (Darts gezogen) oder schon abgeschlossen.</summary>
        VisitLocked
    }
}
