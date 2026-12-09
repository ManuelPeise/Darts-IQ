using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Entities.User
{
    /// <summary>Erweiterte Profildaten (1:1 zu <see cref="UserEntity"/>), getrennt von den Anmeldedaten.</summary>
    public class UserProfileEntity : AEntityBase
    {
        public long UserId { get; set; }
        public UserEntity User { get; set; } = null!;

        [MaxLength(50)]
        public string? DisplayName { get; set; }

        [MaxLength(100)]
        public string? FirstName { get; set; }

        [MaxLength(100)]
        public string? LastName { get; set; }

        public DateOnly? DateOfBirth { get; set; }

        /// <summary>ISO-3166-1 alpha-2, z. B. "DE".</summary>
        [MaxLength(2)]
        public string? Country { get; set; }

        [MaxLength(500)]
        public string? Bio { get; set; }

        /// <summary>Objekt-Schlüssel im Objektspeicher (S3). Das Bild selbst liegt nie in der DB oder im Server-Dateisystem.</summary>
        [MaxLength(255)]
        public string? ProfilePictureKey { get; set; }

        public DateTime? ProfilePictureUpdatedAt { get; set; }
    }
}
