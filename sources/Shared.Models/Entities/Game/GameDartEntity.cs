namespace Shared.Models.Entities.Game
{
    /// <summary>Ein erfasster Dart. Wird nie geändert oder gelöscht – Undo setzt nur <see cref="RevokedAtVersion"/>.</summary>
    public class GameDartEntity : AEntityBase
    {
        public long GameId { get; set; }
        public GameEntity Game { get; set; } = null!;

        /// <summary>Vom Client erzeugte Id (Idempotenz). Eindeutig je Spiel.</summary>
        public Guid ThrowId { get; set; }

        /// <summary>Fortlaufende Nummer je Spiel. Eindeutig je Spiel.</summary>
        public long Sequence { get; set; }

        public long ParticipantId { get; set; }

        public int Segment { get; set; }
        public int Multiplier { get; set; }

        public bool StartsTurn { get; set; }

        public long? RevokedAtVersion { get; set; }
        public long? RevokedByUserId { get; set; }
    }
}
