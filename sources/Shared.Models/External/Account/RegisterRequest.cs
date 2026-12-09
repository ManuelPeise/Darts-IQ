using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Account
{
    public class RegisterRequest
    {
        [Required, StringLength(50, MinimumLength = 3)]
        [RegularExpression("^[a-zA-Z0-9_.-]+$", ErrorMessage = "Nur Buchstaben, Ziffern sowie _ . - erlaubt.")]
        public string Username { get; set; } = null!;

        [Required, EmailAddress, StringLength(255)]
        public string Email { get; set; } = null!;

        [Required, StringLength(128, MinimumLength = 8)]
        public string Password { get; set; } = null!;
    }
}
