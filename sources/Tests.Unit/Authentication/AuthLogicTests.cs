using Logic.Authentication;
using Shared.Enums;
using Shared.Models.Entities.User;
using Shared.Models.External.Auth;
using Shared.Models.Internal.Auth;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Authentication
{
    public class AuthLogicTests
    {
        private readonly FakeUnitOfWork _uow = new();
        private readonly TokenService _tokenService = new(TestSettings.Jwt());
        private readonly AuthLogic _sut;

        public AuthLogicTests()
        {
            _sut = new AuthLogic(_uow.UnitOfWork, _tokenService, TestUsers.Hasher);
        }

        private void GivenUser(UserEntity user)
            => _uow.Users.GetByUsernameOrEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(user);

        [Fact]
        public async Task Login_ValidCredentials_ReturnsTokensAndStoresRefreshToken()
        {
            GivenUser(TestUsers.Create());

            var response = await _sut.LoginAsync(new LoginRequest { UsernameOrEmail = "testuser", Password = TestUsers.Password });

            Assert.False(string.IsNullOrEmpty(response.AccessToken));
            Assert.False(string.IsNullOrEmpty(response.RefreshToken));
            await _uow.RefreshTokens.Received(1).AddAsync(
                Arg.Is<RefreshTokenEntity>(t => t.TokenHash == _tokenService.HashToken(response.RefreshToken)),
                Arg.Any<CancellationToken>());
            await _uow.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Login_WrongPassword_ThrowsInvalidCredentials()
        {
            GivenUser(TestUsers.Create());

            var ex = await Assert.ThrowsAsync<AuthException>(() =>
                _sut.LoginAsync(new LoginRequest { UsernameOrEmail = "testuser", Password = "falsch" }));

            Assert.Equal(AuthErrorTypeEnum.InvalidCredentials, ex.ErrorType);
        }

        [Fact]
        public async Task Login_UnknownUser_ThrowsInvalidCredentials()
        {
            var ex = await Assert.ThrowsAsync<AuthException>(() =>
                _sut.LoginAsync(new LoginRequest { UsernameOrEmail = "niemand", Password = TestUsers.Password }));

            Assert.Equal(AuthErrorTypeEnum.InvalidCredentials, ex.ErrorType);
        }

        [Fact]
        public async Task Login_NotActivated_ThrowsAccountNotActivated()
        {
            GivenUser(TestUsers.Create(activated: false));

            var ex = await Assert.ThrowsAsync<AuthException>(() =>
                _sut.LoginAsync(new LoginRequest { UsernameOrEmail = "testuser", Password = TestUsers.Password }));

            Assert.Equal(AuthErrorTypeEnum.AccountNotActivated, ex.ErrorType);
        }

        [Fact]
        public async Task Refresh_ValidToken_RotatesToken()
        {
            var user = TestUsers.Create();
            var stored = new RefreshTokenEntity
            {
                User = user, UserId = user.Id,
                TokenHash = _tokenService.HashToken("old"),
                ExpiresAt = DateTime.UtcNow.AddDays(1)
            };
            _uow.RefreshTokens.GetByTokenHashAsync(stored.TokenHash, Arg.Any<CancellationToken>()).Returns(stored);

            var response = await _sut.RefreshAsync("old");

            Assert.NotNull(stored.RevokedAt);
            Assert.Equal(_tokenService.HashToken(response.RefreshToken), stored.ReplacedByTokenHash);
        }

        [Fact]
        public async Task Refresh_ReusedRotatedToken_RevokesAllTokensOfUser()
        {
            var user = TestUsers.Create();
            var reused = new RefreshTokenEntity
            {
                User = user, UserId = user.Id,
                TokenHash = _tokenService.HashToken("stolen"),
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                RevokedAt = DateTime.UtcNow.AddMinutes(-5),
                ReplacedByTokenHash = "next"
            };
            var active = new RefreshTokenEntity { UserId = user.Id, TokenHash = "next", ExpiresAt = DateTime.UtcNow.AddDays(1) };
            _uow.RefreshTokens.GetByTokenHashAsync(reused.TokenHash, Arg.Any<CancellationToken>()).Returns(reused);
            _uow.RefreshTokens.GetActiveByUserIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(new[] { active });

            var ex = await Assert.ThrowsAsync<AuthException>(() => _sut.RefreshAsync("stolen"));

            Assert.Equal(AuthErrorTypeEnum.InvalidRefreshToken, ex.ErrorType);
            Assert.NotNull(active.RevokedAt);
        }

        [Fact]
        public async Task Refresh_ExpiredToken_Throws()
        {
            var user = TestUsers.Create();
            var expired = new RefreshTokenEntity
            {
                User = user, UserId = user.Id,
                TokenHash = _tokenService.HashToken("expired"),
                ExpiresAt = DateTime.UtcNow.AddMinutes(-1)
            };
            _uow.RefreshTokens.GetByTokenHashAsync(expired.TokenHash, Arg.Any<CancellationToken>()).Returns(expired);

            await Assert.ThrowsAsync<AuthException>(() => _sut.RefreshAsync("expired"));
        }
    }
}
