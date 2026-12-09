namespace Shared.Models.Entities.Game
{
    /// <summary>
    /// Kennzahlen eines registrierten Spielers je abgeschlossenem Leg – für schnelle Auswertungen.
    /// Wird bei jeder Änderung am Spiel mit dem berechneten Stand abgeglichen (auch bei Undo).
    /// </summary>
    public class PlayerLegStatsEntity : AEntityBase
    {
        public long GameId { get; set; }
        public GameEntity Game { get; set; } = null!;

        public long ParticipantId { get; set; }
        public long UserId { get; set; }
        public int LegNumber { get; set; }

        public bool Won { get; set; }
        public int DartsThrown { get; set; }
        public int PointsScored { get; set; }
        public int First9Darts { get; set; }
        public int First9Points { get; set; }
        public int CheckoutAttempts { get; set; }
        public int CheckoutHits { get; set; }
        public int? CheckoutScore { get; set; }
        public int Count180 { get; set; }
        public int Count140Plus { get; set; }
        public int Count100Plus { get; set; }
    }
}
