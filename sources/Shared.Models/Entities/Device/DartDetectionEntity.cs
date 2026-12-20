using Shared.Enums;

namespace Shared.Models.Entities.Device
{
    /// <summary>
    /// Ein Dart einer Aufnahme: von der Kamera erkannt oder am Board nachgetragen. Das erkannte Feld bleibt bei Korrekturen erhalten.
    /// </summary>
    public class DartDetectionEntity : AEntityBase
    {
        public long VisitId { get; set; }
        public BoardVisitEntity Visit { get; set; } = null!;

        /// <summary>Kennung des Wurfs aus der App (bei Nachträgen vom Server). Eindeutig.</summary>
        public Guid ThrowId { get; set; }

        /// <summary>Reihenfolge in der Aufnahme.</summary>
        public int Order { get; set; }

        /// <summary>Erkanntes Feld; leer bei Nachträgen.</summary>
        public int? DetectedSegment { get; set; }
        public int? DetectedMultiplier { get; set; }

        /// <summary>Feld, das zählt.</summary>
        public int Segment { get; set; }
        public int Multiplier { get; set; }

        /// <summary>Kamera war sich nicht sicher („Geschätzt“).</summary>
        public bool IsEstimated { get; set; }

        /// <summary>Zu spät eingetroffen.</summary>
        public bool IsLate { get; set; }

        /// <summary>Am Board als „kein Dart“ markiert.</summary>
        public bool IsRemoved { get; set; }

        /// <summary>Am Board geprüft oder korrigiert.</summary>
        public DateTime? CorrectedAt { get; set; }

        /// <summary>Lage auf der Scheibe in mm, Ursprung Bullseye; leer, wenn nicht verlässlich.</summary>
        public double? PositionXMm { get; set; }
        public double? PositionYMm { get; set; }

        public DetectionOutcomeEnum Outcome { get; set; }

        /// <summary>ThrowId des zugehörigen Darts in game_darts (weicht nach Korrekturen von <see cref="ThrowId"/> ab).</summary>
        public Guid? BookedThrowId { get; set; }

        /// <summary>Zählt mit, sofern der Zug noch läuft.</summary>
        public bool IsEffective => !IsRemoved && (!IsLate || CorrectedAt != null);
    }
}
