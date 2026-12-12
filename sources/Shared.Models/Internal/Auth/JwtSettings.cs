using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Internal.Auth
{
    public class JwtSettings
    {
        public const string SectionName = "Jwt";

        [Required]
        public string Issuer { get; set; } = null!;

        [Required]
        public string Audience { get; set; } = null!;

        /// <summary>HMAC-SHA256-Schlüssel, mindestens 32 Zeichen. Nicht ins Repo committen.</summary>
        [Required, MinLength(32)]
        public string SigningKey { get; set; } = null!;

        [Range(1, 1440)]
        public int AccessTokenMinutes { get; set; } = 15;

        [Range(1, 365)]
        public int RefreshTokenDays { get; set; } = 7;
    }
}
