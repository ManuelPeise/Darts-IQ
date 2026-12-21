using Shared.Enums;

namespace Shared.Models.Entities.Device
{
    /// <summary>
    /// Alle Darts zwischen zwei leeren Scheiben. Der erste gezählte Dart bindet die Aufnahme an Spiel und Spieler am Zug –
    /// so zählt ein überzähliger Dart nie für den Nächsten.
    /// </summary>
    public class BoardVisitEntity : AEntityBase
    {
        /// <summary>Leer, wenn das Board gelöscht wurde (die Positionen bleiben für Auswertungen).</summary>
        public long? DeviceId { get; set; }
        public InputDeviceEntity? Device { get; set; }

        /// <summary>Von der App erzeugte Kennung der Aufnahme. Eindeutig je Board.</summary>
        public Guid RoundId { get; set; }

        public BoardVisitStatusEnum Status { get; set; }

        /// <summary>Scheibe war leer (oder „Aufnahme abschließen“): ab hier keine Korrektur mehr.</summary>
        public DateTime? PulledAt { get; set; }

        public long? GameId { get; set; }
        public long? ParticipantId { get; set; }

        /// <summary>Prüfstufe des Spiels, übernommen beim Zuordnen.</summary>
        public DetectionReviewEnum Review { get; set; }

        /// <summary>Letzter gültiger Dart vor der Aufnahme. Alles danach gehört der Aufnahme.</summary>
        public long AfterSequence { get; set; }

        /// <summary>Darts, die bis zum Ende des Zuges fehlen; 0 = Zug vorbei.</summary>
        public int MissingDarts { get; set; }

        /// <summary>Concurrency-Token: Korrektur am Board und neuer Dart der Kamera gleichzeitig.</summary>
        public long Version { get; set; }

        public ICollection<DartDetectionEntity> Detections { get; set; } = new List<DartDetectionEntity>();
    }
}
