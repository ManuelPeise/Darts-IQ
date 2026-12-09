namespace Shared.Enums
{
    /// <summary>
    /// Optionale Profilfelder, die der Spieler für andere freigeben kann (Flags).
    /// Standard: <see cref="None"/> – nichts wird ohne aktive Freigabe geteilt.
    /// Werte nie ändern; neue Felder bekommen die nächste Zweierpotenz.
    /// </summary>
    [Flags]
    public enum ProfileFieldEnum
    {
        None = 0,
        RealName = 1 << 0,
        DateOfBirth = 1 << 1,
        Age = 1 << 2,
        Country = 1 << 3,
        Bio = 1 << 4,
        ProfilePicture = 1 << 5,

        /// <summary>Spielstatistiken (Averages, Doppelquoten, Heatmap, Training).</summary>
        Statistics = 1 << 6
    }
}
