using Shared.Enums;

namespace Shared.Models.External.Profile
{
    public class UserProfileDto
    {
        public long UserId { get; set; }
        public string Username { get; set; } = null!;
        public string? DisplayName { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public DateOnly? DateOfBirth { get; set; }
        public string? Country { get; set; }
        public string? Bio { get; set; }

        /// <summary>Relativer API-Pfad zum Profilbild (mit Versions-Parameter für Caching), null wenn keins vorhanden.</summary>
        public string? ProfilePictureUrl { get; set; }
        public DateTime? ProfilePictureUpdatedAt { get; set; }

        public ProfileVisibilityEnum Visibility { get; set; }
        public IReadOnlyList<ProfileFieldEnum> SharedFields { get; set; } = [];
        public DateTime? VisibilityChangedAt { get; set; }
    }
}
