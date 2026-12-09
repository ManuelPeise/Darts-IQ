using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Account
{
    public class ForgotPasswordRequest
    {
        [Required, EmailAddress, StringLength(255)]
        public string Email { get; set; } = null!;
    }
}
