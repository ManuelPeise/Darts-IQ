namespace Shared.Models.Internal.Device
{
    /// <summary>Feste Regeln für Darts der Kamera.</summary>
    public static class DetectionRules
    {
        /// <summary>Ältere Darts (Netzausfall) zählen nicht von selbst: Sie könnten inzwischen von Hand eingegeben sein.</summary>
        public static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(10);
    }
}
