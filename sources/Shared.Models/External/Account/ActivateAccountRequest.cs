using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Account
{
    public class ActivateAccountRequest
    {
        [Required]
        public string Token { get; set; } = null!;
    }
}
