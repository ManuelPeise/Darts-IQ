using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Account
{
    public class ResetPasswordRequest
    {
        [Required]
        public string Token { get; set; } = null!;

        [Required, StringLength(128, MinimumLength = 8)]
        public string NewPassword { get; set; } = null!;
    }
}
