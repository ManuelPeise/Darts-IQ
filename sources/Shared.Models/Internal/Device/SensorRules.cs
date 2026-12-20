namespace Shared.Models.Internal.Device
{
    /// <summary>Feste Regeln für Kameras am Board.</summary>
    public static class SensorRules
    {
        /// <summary>Länger als beim Spielercode: Die App muss erst geöffnet und das Handy in die Hand genommen werden.</summary>
        public static readonly TimeSpan PairingCodeLifetime = TimeSpan.FromMinutes(5);

        /// <summary>Ohne Statusmeldung gilt die Kamera danach als getrennt (die App meldet sich alle 5 s).</summary>
        public static readonly TimeSpan OfflineAfter = TimeSpan.FromSeconds(15);

        /// <summary>So lange bekommt die Kamera die Meldung „Scheibe ist leer“; danach steckt vielleicht schon der nächste Dart.</summary>
        public static readonly TimeSpan EmptyBoardRequestLifetime = TimeSpan.FromSeconds(10);

        /// <summary>Höchstens so viele Korrekturen je Statusmeldung; der Rest folgt mit der nächsten.</summary>
        public const int MaxCorrections = 50;
    }
}
