using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.Entities.User
{
    public class UserEntity : AEntityBase
    {
        [MaxLength(50)]
        public string Username { get; set; } = null!;

        [MaxLength(255)]
        public string Email { get; set; } = null!;

        [MaxLength(500)]
        public string PasswordHash { get; set; } = null!;

        public UserRoleEnum Roles { get; set; } = UserRoleEnum.User;

        public bool IsActive { get; set; } = true;

        /// <summary>Zeitpunkt der Aktivierung über den Link in der E-Mail. null = noch nicht aktiviert.</summary>
        public DateTime? ActivatedAt { get; set; }

        public bool IsActivated => ActivatedAt != null;

        public DateTime? LastLoginAt { get; set; }

        public UserProfileEntity? Profile { get; set; }

        public ICollection<RefreshTokenEntity> RefreshTokens { get; set; } = new List<RefreshTokenEntity>();

        public ICollection<AccountActivationTokenEntity> ActivationTokens { get; set; } = new List<AccountActivationTokenEntity>();

        public ICollection<PasswordResetTokenEntity> PasswordResetTokens { get; set; } = new List<PasswordResetTokenEntity>();
    }
}
