using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Auth
{
    public class LoginRequest
    {
        /// <summary>Benutzername oder E-Mail.</summary>
        [Required, StringLength(255)]
        public string UsernameOrEmail { get; set; } = null!;

        [Required, StringLength(128)]
        public string Password { get; set; } = null!;
    }
}
