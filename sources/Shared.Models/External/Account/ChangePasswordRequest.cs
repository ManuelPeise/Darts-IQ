using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Account
{
    public class ChangePasswordRequest
    {
        [Required, StringLength(128)]
        public string CurrentPassword { get; set; } = null!;

        [Required, StringLength(128, MinimumLength = 8)]
        public string NewPassword { get; set; } = null!;
    }
}
