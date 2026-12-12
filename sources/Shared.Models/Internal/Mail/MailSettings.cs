using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Internal.Mail
{
    public class MailSettings
    {
        public const string SectionName = "Mail";

        [Required]
        public string Host { get; set; } = null!;

        [Range(1, 65535)]
        public int Port { get; set; } = 1025;

        /// <summary>TLS verwenden (Port 465 = SSL, 587 = STARTTLS, automatisch erkannt). Für Mailpit lokal: false.</summary>
        public bool UseSsl { get; set; }

        public string? Username { get; set; }
        public string? Password { get; set; }

        [Required, EmailAddress]
        public string FromAddress { get; set; } = null!;

        [Required]
        public string FromName { get; set; } = null!;
    }
}
