using Logic.Administration;
using Shared.Enums;
using Shared.Models.Entities.User;
using Shared.Models.External.Admin;
using Shared.Models.Internal.Admin;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Administration
{
    public class AdminLogicTests
    {
        private const long AdminId = 1;

        private readonly FakeUnitOfWork _uow = new();
        private readonly AdminLogic _sut;

        public AdminLogicTests()
        {
            _sut = new AdminLogic(_uow.UnitOfWork);
        }

        private UserEntity GivenUser(long id, UserRoleEnum roles = UserRoleEnum.User, bool active = true)
        {
            var user = TestUsers.Create(id: id, roles: roles, active: active);
            _uow.Users.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(user);
            return user;
        }

        private void GivenActiveAdminCount(int count)
            => _uow.Users.CountActiveWithRoleAsync(UserRoleEnum.Admin, Arg.Any<CancellationToken>()).Returns(count);

        private RefreshTokenEntity GivenSession(long userId)
        {
            var session = new RefreshTokenEntity { UserId = userId, TokenHash = "x", ExpiresAt = DateTime.UtcNow.AddDays(1) };
            _uow.RefreshTokens.GetActiveByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(new[] { session });
            return session;
        }

        [Fact]
        public async Task GetUsers_ClampsPagingAndMapsResult()
        {
            _uow.Users.SearchAsync("max", 0, 100, Arg.Any<CancellationToken>())
                .Returns((new List<UserEntity> { TestUsers.Create(id: 5) }, 1));

            var result = await _sut.GetUsersAsync(new AdminUserQuery { Search = "max", Page = 0, PageSize = 500 });

            Assert.Equal(1, result.Page);
            Assert.Equal(100, result.PageSize);
            Assert.Equal(1, result.TotalCount);
            Assert.Single(result.Items);
        }

        [Fact]
        public async Task GetUser_Unknown_ThrowsUserNotFound()
        {
            var ex = await Assert.ThrowsAsync<AdminException>(() => _sut.GetUserAsync(42));
            Assert.Equal(AdminErrorTypeEnum.UserNotFound, ex.ErrorType);
        }

        [Fact]
        public async Task SetRoles_GrantAdmin_UpdatesRolesAndRevokesSessions()
        {
            var user = GivenUser(2);
            var session = GivenSession(2);

            var dto = await _sut.SetRolesAsync(AdminId, 2, new UpdateUserRolesRequest { Roles = [UserRoleEnum.User, UserRoleEnum.Admin] });

            Assert.Equal(UserRoleEnum.User | UserRoleEnum.Admin, user.Roles);
            Assert.Equal(new[] { "User", "Admin" }, dto.Roles);
            Assert.NotNull(session.RevokedAt);
        }

        [Fact]
        public async Task SetRoles_Empty_ThrowsInvalidRoles()
        {
            GivenUser(2);

            var ex = await Assert.ThrowsAsync<AdminException>(() =>
                _sut.SetRolesAsync(AdminId, 2, new UpdateUserRolesRequest { Roles = [UserRoleEnum.None] }));

            Assert.Equal(AdminErrorTypeEnum.InvalidRoles, ex.ErrorType);
        }

        [Fact]
        public async Task SetRoles_RemoveOwnAdmin_ThrowsCannotModifySelf()
        {
            GivenUser(AdminId, UserRoleEnum.User | UserRoleEnum.Admin);
            GivenActiveAdminCount(3);

            var ex = await Assert.ThrowsAsync<AdminException>(() =>
                _sut.SetRolesAsync(AdminId, AdminId, new UpdateUserRolesRequest { Roles = [UserRoleEnum.User] }));

            Assert.Equal(AdminErrorTypeEnum.CannotModifySelf, ex.ErrorType);
        }

        [Fact]
        public async Task SetRoles_RemoveLastAdmin_ThrowsLastAdmin()
        {
            var other = GivenUser(2, UserRoleEnum.User | UserRoleEnum.Admin);
            GivenActiveAdminCount(1);

            var ex = await Assert.ThrowsAsync<AdminException>(() =>
                _sut.SetRolesAsync(AdminId, 2, new UpdateUserRolesRequest { Roles = [UserRoleEnum.User] }));

            Assert.Equal(AdminErrorTypeEnum.LastAdmin, ex.ErrorType);
            Assert.True(other.Roles.HasFlag(UserRoleEnum.Admin));
        }

        [Fact]
        public async Task SetRoles_RemoveAdmin_WithOtherAdmins_Succeeds()
        {
            var other = GivenUser(2, UserRoleEnum.User | UserRoleEnum.Admin);
            GivenActiveAdminCount(2);

            await _sut.SetRolesAsync(AdminId, 2, new UpdateUserRolesRequest { Roles = [UserRoleEnum.User] });

            Assert.Equal(UserRoleEnum.User, other.Roles);
        }

        [Fact]
        public async Task Lock_Self_ThrowsCannotModifySelf()
        {
            var ex = await Assert.ThrowsAsync<AdminException>(() => _sut.LockAsync(AdminId, AdminId));
            Assert.Equal(AdminErrorTypeEnum.CannotModifySelf, ex.ErrorType);
        }

        [Fact]
        public async Task Lock_User_DeactivatesAndRevokesSessions()
        {
            var user = GivenUser(2);
            var session = GivenSession(2);

            var dto = await _sut.LockAsync(AdminId, 2);

            Assert.False(user.IsActive);
            Assert.False(dto.IsActive);
            Assert.NotNull(session.RevokedAt);
        }

        [Fact]
        public async Task Lock_LastAdmin_ThrowsLastAdmin()
        {
            GivenUser(2, UserRoleEnum.User | UserRoleEnum.Admin);
            GivenActiveAdminCount(1);

            var ex = await Assert.ThrowsAsync<AdminException>(() => _sut.LockAsync(AdminId, 2));
            Assert.Equal(AdminErrorTypeEnum.LastAdmin, ex.ErrorType);
        }

        [Fact]
        public async Task Unlock_ReactivatesUser()
        {
            var user = GivenUser(2, active: false);

            await _sut.UnlockAsync(2);

            Assert.True(user.IsActive);
        }

        [Fact]
        public async Task Activate_SetsActivatedAtAndInvalidatesOpenTokens()
        {
            var user = TestUsers.Create(id: 2, activated: false);
            _uow.Users.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(user);
            var open = new AccountActivationTokenEntity { UserId = 2, TokenHash = "t", ExpiresAt = DateTime.UtcNow.AddHours(1) };
            _uow.ActivationTokens.GetOpenByUserIdAsync(2, Arg.Any<CancellationToken>()).Returns(new[] { open });

            var dto = await _sut.ActivateAsync(2);

            Assert.True(user.IsActivated);
            Assert.True(dto.IsActivated);
            Assert.NotNull(open.UsedAt);
        }
    }
}
