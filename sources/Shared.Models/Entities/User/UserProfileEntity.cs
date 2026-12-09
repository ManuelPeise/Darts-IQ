using System.ComponentModel.DataAnnotations;
using Shared.Enums;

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

        /// <summary>Wer das Profil sehen darf. Standard: nur angemeldete Spieler.</summary>
        public ProfileVisibilityEnum Visibility { get; set; } = ProfileVisibilityEnum.Members;

        /// <summary>Für andere freigegebene optionale Felder. Standard: keine.</summary>
        public ProfileFieldEnum SharedFields { get; set; } = ProfileFieldEnum.None;

        /// <summary>Zeitpunkt der letzten Änderung an Sichtbarkeit/Freigaben (Nachweis der Zustimmung).</summary>
        public DateTime? VisibilityChangedAt { get; set; }

        /// <summary>
        /// Zeitpunkt des letzten Bild-Uploads, null = kein Profilbild.
        /// Das Bild selbst liegt in <see cref="UserProfilePictureEntity"/>, damit es nicht bei jedem Profilzugriff mitgeladen wird.
        /// </summary>
        public DateTime? ProfilePictureUpdatedAt { get; set; }
    }
}
