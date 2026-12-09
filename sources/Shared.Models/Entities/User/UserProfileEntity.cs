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

        /// <summary>
        /// Zeitpunkt des letzten Bild-Uploads, null = kein Profilbild.
        /// Das Bild selbst liegt in <see cref="UserProfilePictureEntity"/>, damit es nicht bei jedem Profilzugriff mitgeladen wird.
        /// </summary>
        public DateTime? ProfilePictureUpdatedAt { get; set; }
    }
}
