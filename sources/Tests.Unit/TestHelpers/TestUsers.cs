using Microsoft.AspNetCore.Identity;
using Shared.Enums;
using Shared.Models.Entities.User;

namespace Tests.Unit.TestHelpers
{
    public static class TestUsers
    {
        public const string Password = "Passw0rd!123";

        public static readonly PasswordHasher<UserEntity> Hasher = new();

        public static UserEntity Create(
            long id = 1,
            bool activated = true,
            bool active = true,
            UserRoleEnum roles = UserRoleEnum.User)
        {
            var user = new UserEntity
            {
                Id = id,
                Username = "testuser",
                Email = "test@darts-iq.local",
                Roles = roles,
                IsActive = active,
                ActivatedAt = activated ? DateTime.UtcNow.AddDays(-1) : null
            };
            user.PasswordHash = Hasher.HashPassword(user, Password);
            return user;
        }
    }
}
