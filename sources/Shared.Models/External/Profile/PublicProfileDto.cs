namespace Shared.Models.External.Profile
{
    /// <summary>
    /// Profil eines anderen Spielers – enthält nur, was dieser freigegeben hat.
    /// Nicht freigegebene Felder sind null und werden nicht serialisiert.
    /// </summary>
    public class PublicProfileDto
    {
        public long UserId { get; set; }
        public string DisplayName { get; set; } = null!;
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public DateOnly? DateOfBirth { get; set; }
        public int? Age { get; set; }
        public string? Country { get; set; }
        public string? Bio { get; set; }
        public string? ProfilePictureUrl { get; set; }
    }
}
