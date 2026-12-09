using Shared.Enums;

namespace Tests.Unit.Common
{
    public class UserRoleEnumExtensionsTests
    {
        [Fact]
        public void ToRoleNames_SingleRole_ReturnsOneName()
            => Assert.Equal(new[] { "User" }, UserRoleEnum.User.ToRoleNames());

        [Fact]
        public void ToRoleNames_MultipleRoles_ReturnsAllNames()
            => Assert.Equal(new[] { "User", "Admin" }, (UserRoleEnum.User | UserRoleEnum.Admin).ToRoleNames());

        [Fact]
        public void ToRoleNames_None_ReturnsEmpty()
            => Assert.Empty(UserRoleEnum.None.ToRoleNames());
    }
}
