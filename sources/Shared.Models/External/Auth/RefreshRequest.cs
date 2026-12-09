using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Auth
{
    public class RefreshRequest
    {
        [Required]
        public string RefreshToken { get; set; } = null!;
    }
}
