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

        public DateTime? LastLoginAt { get; set; }

        public ICollection<RefreshTokenEntity> RefreshTokens { get; set; } = new List<RefreshTokenEntity>();
    }
}
