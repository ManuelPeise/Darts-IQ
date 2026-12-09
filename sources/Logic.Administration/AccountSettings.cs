using System.ComponentModel.DataAnnotations;

namespace Logic.Administration
{
    public class AccountSettings
    {
        public const string SectionName = "Account";

        /// <summary>Link in der Aktivierungs-E-Mail. {token} wird durch den Token ersetzt.</summary>
        [Required]
        public string ActivationUrl { get; set; } = null!;

        [Range(1, 720)]
        public int ActivationTokenHours { get; set; } = 24;
    }
}
