namespace Shared.Models.Internal.Admin
{
    /// <summary>
    /// Zugangsdaten für den ersten Administrator. Wird nur verwendet, wenn noch kein aktiver Admin existiert.
    /// In Produktion per Umgebungsvariablen setzen und nach dem ersten Start wieder entfernen.
    /// </summary>
    public class AdminSeedSettings
    {
        public const string SectionName = "AdminSeed";

        public string? Username { get; set; }
        public string? Email { get; set; }
        public string? Password { get; set; }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(Password);
    }
}
