namespace Shared.Models.Internal.Game
{
    /// <summary>Feste Regeln für den Caller.</summary>
    public static class AnnouncementRules
    {
        /// <summary>Ältere Ansagen werden nicht nachgeholt (Neustart, Verbindungsabbruch).</summary>
        public static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(10);

        /// <summary>So lange hält die API eine wartende Anfrage der Kamera-App offen.</summary>
        public static readonly TimeSpan LongPoll = TimeSpan.FromSeconds(20);
    }
}
