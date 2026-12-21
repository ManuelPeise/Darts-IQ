namespace Shared.Enums
{
    /// <summary>Kamera-Spiel: Welche Darts das Board nach dem Ziehen zur Prüfung vorlegt, bevor die Aufnahme gebucht wird.</summary>
    public enum DetectionReviewEnum
    {
        /// <summary>Keine Prüfung: Ziehen bestätigt die Aufnahme.</summary>
        Off = 0,

        /// <summary>Nur Darts, bei denen sich die Kamera nicht sicher war („Geschätzt“).</summary>
        Estimated = 1,

        /// <summary>Jeder erkannte Dart.</summary>
        All = 2
    }
}
