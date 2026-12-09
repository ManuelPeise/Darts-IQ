using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Game
{
    public class ThrowRequest
    {
        /// <summary>Vom Client erzeugte Id; bei Wiederholung derselben Anfrage wird der Dart nicht doppelt gezählt.</summary>
        [Required]
        public Guid ThrowId { get; set; }

        [Required]
        public long ParticipantId { get; set; }

        /// <summary>Version des zuletzt gesehenen Spielstands.</summary>
        [Required]
        public long ExpectedVersion { get; set; }

        /// <summary>0 = daneben, 1–20, 25 = Bull.</summary>
        [Range(0, 25)]
        public int Segment { get; set; }

        /// <summary>1 = Single, 2 = Double, 3 = Triple.</summary>
        [Range(1, 3)]
        public int Multiplier { get; set; } = 1;
    }

    public class VersionRequest
    {
        [Required]
        public long ExpectedVersion { get; set; }
    }
}
