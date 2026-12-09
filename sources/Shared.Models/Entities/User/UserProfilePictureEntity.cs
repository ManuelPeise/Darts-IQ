using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Entities.User
{
    /// <summary>
    /// Profilbild als Binärdaten in der Datenbank (1:1 zu <see cref="UserEntity"/>).
    /// Eigene Tabelle, damit die Bilddaten nur geladen werden, wenn das Bild wirklich abgerufen wird.
    /// </summary>
    public class UserProfilePictureEntity : AEntityBase
    {
        public long UserId { get; set; }
        public UserEntity User { get; set; } = null!;

        /// <summary>Neu kodiertes Bild (512×512 WebP, ohne Metadaten) – typischerweise 20–80 KB.</summary>
        public byte[] Content { get; set; } = [];

        [MaxLength(50)]
        public string ContentType { get; set; } = null!;

        public int SizeBytes { get; set; }
    }
}
