namespace Shared.Enums
{
    public enum OnlineMatchStatusEnum
    {
        /// <summary>Wartet auf Mitspieler (Warteraum).</summary>
        Open = 0,

        /// <summary>Alle Plätze belegt, Spiel läuft oder ist beendet (siehe GameId).</summary>
        Started = 1,

        /// <summary>Vom Gastgeber abgebrochen, bevor es losging.</summary>
        Cancelled = 2
    }
}
