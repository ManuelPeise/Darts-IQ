namespace Shared.Enums
{
    /// <summary>Was aus einem erkannten Dart im Spiel geworden ist.</summary>
    public enum DetectionOutcomeEnum
    {
        /// <summary>Wartet: Die vorige Aufnahme ist noch offen oder ein Bot ist am Zug.</summary>
        Held = 0,

        /// <summary>Zählt im Spiel.</summary>
        Counted = 1,

        /// <summary>Beendet das Spiel; gezählt wird er beim Ziehen.</summary>
        WinPending = 2,

        /// <summary>Überzählig: Die Aufnahme war schon vorbei (Bust, Checkout, drei Darts).</summary>
        Extra = 3,

        /// <summary>Zu spät eingetroffen: zählt erst, wenn er am Board übernommen wird.</summary>
        Late = 4,

        /// <summary>Am Board als „kein Dart“ markiert.</summary>
        Removed = 5,

        /// <summary>Kein passendes Spiel.</summary>
        Ignored = 6
    }
}
