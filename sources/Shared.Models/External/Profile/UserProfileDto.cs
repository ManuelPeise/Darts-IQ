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

        /// <summary>Zeitlich begrenzte (vorsignierte) URL zum Profilbild, null wenn keins vorhanden.</summary>
        public string? ProfilePictureUrl { get; set; }
        public DateTime? ProfilePictureUpdatedAt { get; set; }
    }
}
