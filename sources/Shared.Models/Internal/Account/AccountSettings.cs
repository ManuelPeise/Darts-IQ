using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Internal.Account
{
    public class AccountSettings
    {
        public const string SectionName = "Account";

        /// <summary>Link in der Aktivierungs-E-Mail. {token} wird durch den Token ersetzt.</summary>
        [Required]
        public string ActivationUrl { get; set; } = null!;

        [Range(1, 720)]
        public int ActivationTokenHours { get; set; } = 24;

        /// <summary>Link in der Passwort-Reset-E-Mail (Frontend-Seite). {token} wird durch den Token ersetzt.</summary>
        [Required]
        public string PasswordResetUrl { get; set; } = null!;

        [Range(5, 1440)]
        public int PasswordResetTokenMinutes { get; set; } = 60;
    }
}
