using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Entities.User
{
    public class RefreshTokenEntity : AEntityBase
    {
        public long UserId { get; set; }
        public UserEntity User { get; set; } = null!;

        /// <summary>SHA256-Hash (Base64) des Tokens. Der Klartext wird nie gespeichert.</summary>
        [MaxLength(100)]
        public string TokenHash { get; set; } = null!;

        public DateTime ExpiresAt { get; set; }

        public DateTime? RevokedAt { get; set; }

        [MaxLength(100)]
        public string? ReplacedByTokenHash { get; set; }

        public bool IsExpired(DateTime utcNow) => utcNow >= ExpiresAt;

        public bool IsActive(DateTime utcNow) => RevokedAt == null && !IsExpired(utcNow);
    }
}
