using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.External.Device
{
    // ---- Kamera

    public class DetectedDartRequest
    {
        /// <summary>Von der App erzeugt; bei Wiederholung derselben Anfrage beibehalten.</summary>
        [Required]
        public Guid? ThrowId { get; set; }

        /// <summary>Gleich für alle Darts zwischen zwei leeren Scheiben.</summary>
        [Required]
        public Guid? RoundId { get; set; }

        /// <summary>0 = daneben, 1–20, 25 = Bull.</summary>
        [Required, Range(0, 25)]
        public int? Segment { get; set; }

        /// <summary>1 = Single, 2 = Double, 3 = Triple.</summary>
        [Required, Range(1, 3)]
        public int? Multiplier { get; set; }

        /// <summary>Kamera ist sich nicht sicher („Geschätzt“).</summary>
        public bool IsEstimated { get; set; }

        /// <summary>Lage auf der Scheibe in mm (Normmaße), Ursprung Bullseye, y nach oben. Auch bei „Geschätzt“.</summary>
        [Range(-300, 300)]
        public double? PositionXMm { get; set; }

        [Range(-300, 300)]
        public double? PositionYMm { get; set; }

        /// <summary>Zeit seit dem Foto. Bei jedem Sendeversuch neu berechnen (die Uhren von App und Server sind nicht gleich).</summary>
        [Range(0, long.MaxValue)]
        public long AgeMs { get; set; }
    }

    public class DetectedDartResponse
    {
        public DetectionOutcomeEnum Outcome { get; set; }
    }

    public class RoundEndRequest
    {
        [Required]
        public Guid? RoundId { get; set; }
    }

    // ---- Board

    public class ActiveGameRequest
    {
        /// <summary>Geöffnetes Spiel; null = keins.</summary>
        public long? GameId { get; set; }
    }

    public class VisitDartRequest
    {
        [Required, Range(0, 25)]
        public int? Segment { get; set; }

        [Required, Range(1, 3)]
        public int? Multiplier { get; set; }

        /// <summary>Auf der Scheibe verschoben oder gesetzt: Lage in mm. Ohne Angabe verfällt die Lage, wenn sich das Feld ändert.</summary>
        [Range(-300, 300)]
        public double? PositionXMm { get; set; }

        [Range(-300, 300)]
        public double? PositionYMm { get; set; }
    }

    public class AddVisitDartRequest : VisitDartRequest
    {
        /// <summary>Stelle in der Aufnahme (0 = vorn); null = hinten. Die Reihenfolge entscheidet über Bust und Checkout.</summary>
        [Range(0, 100)]
        public int? Index { get; set; }
    }

    public class CurrentVisitDto
    {
        public long? ActiveGameId { get; set; }

        /// <summary>Älteste nicht abgeschlossene Aufnahme; null = keine.</summary>
        public VisitDto? Visit { get; set; }

        /// <summary>Darts der nächsten Aufnahme, die auf den Abschluss dieser warten.</summary>
        public int WaitingDarts { get; set; }
    }

    public class VisitDto
    {
        public long VisitId { get; set; }
        public BoardVisitStatusEnum Status { get; set; }
        public long? GameId { get; set; }
        public long? ParticipantId { get; set; }

        /// <summary>Darts bis zum Ende des Zuges. Bei AwaitingDarts fragt das Board genau so viele ab.</summary>
        public int MissingDarts { get; set; }

        /// <summary>Darts stecken noch oder werden gerade geprüft (AwaitingReview): korrigieren ist erlaubt.</summary>
        public bool CanCorrect { get; set; }

        public IReadOnlyList<VisitDartDto> Darts { get; set; } = [];
    }

    public class VisitDartDto
    {
        public long DetectionId { get; set; }
        public int Segment { get; set; }
        public int Multiplier { get; set; }

        /// <summary>z. B. "T20", "D16", "Bull", "Miss".</summary>
        public string Label { get; set; } = null!;

        /// <summary>Geschätzt und noch nicht am Board geprüft.</summary>
        public bool IsEstimated { get; set; }

        /// <summary>Am Board nachgetragen.</summary>
        public bool IsManual { get; set; }

        /// <summary>Muss laut Prüfstufe des Spiels noch bestätigt werden (bei AwaitingReview hervorheben).</summary>
        public bool NeedsReview { get; set; }

        public DetectionOutcomeEnum Outcome { get; set; }

        /// <summary>Lage in mm (Normmaße), Ursprung Bullseye, y nach oben; leer, wenn nicht bekannt.</summary>
        public double? PositionXMm { get; set; }
        public double? PositionYMm { get; set; }
    }
}
