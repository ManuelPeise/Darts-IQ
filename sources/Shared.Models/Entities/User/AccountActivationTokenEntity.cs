using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Entities.User
{
    public class AccountActivationTokenEntity : AEntityBase
    {
        public long UserId { get; set; }
        public UserEntity User { get; set; } = null!;

        /// <summary>SHA256-Hash (Base64) des Tokens. Der Klartext steht nur im Link der E-Mail.</summary>
        [MaxLength(100)]
        public string TokenHash { get; set; } = null!;

        public DateTime ExpiresAt { get; set; }

        /// <summary>Eingelöst oder durch einen neueren Token ersetzt.</summary>
        public DateTime? UsedAt { get; set; }

        public bool IsValid(DateTime utcNow) => UsedAt == null && utcNow < ExpiresAt;
    }
}
