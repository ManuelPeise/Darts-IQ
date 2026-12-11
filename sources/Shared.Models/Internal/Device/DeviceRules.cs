namespace Shared.Models.Internal.Device
{
    /// <summary>Feste Regeln für Eingabegeräte (siehe docs/play-concept.md).</summary>
    public static class DeviceRules
    {
        /// <summary>Sitzung endet nach so langer Zeit ohne Aktivität (kein Dart, kein Spiel).</summary>
        public static readonly TimeSpan SessionIdleTimeout = TimeSpan.FromHours(4);

        /// <summary>Gültigkeit eines Kopplungscodes (QR-Code wechselt entsprechend).</summary>
        public static readonly TimeSpan PairingCodeLifetime = TimeSpan.FromSeconds(90);

        /// <summary>Höchstens so viele Geräte je Besitzer.</summary>
        public const int MaxDevicesPerOwner = 10;
    }
}
