using Logic.Administration;
using Logic.Shared.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Enums;
using Shared.Interfaces.Services;
using Shared.Models.Entities.User;
using Shared.Models.External.Account;
using Shared.Models.Internal.Auth;
using Shared.Models.Internal.Mail;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Administration
{
    public class AccountLogicTests
    {
        private const string NewPassword = "Neu3sPassw0rt!";

        private readonly FakeUnitOfWork _uow = new();
        private readonly IEmailSender _mail = Substitute.For<IEmailSender>();
        private readonly AccountLogic _sut;

        public AccountLogicTests()
        {
            _sut = new AccountLogic(_uow.UnitOfWork, TestUsers.Hasher, _mail, TestSettings.Account(), NullLogger<AccountLogic>.Instance);
        }

        private static bool PasswordMatches(UserEntity user, string password)
            => TestUsers.Hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;

        // ---------- Registrierung / Aktivierung ----------

        [Fact]
        public async Task Register_NewUser_CreatesInactiveUserAndSendsActivationMail()
        {
            UserEntity? created = null;
            await _uow.Users.AddAsync(Arg.Do<UserEntity>(u => created = u), Arg.Any<CancellationToken>());

            var dto = await _sut.RegisterAsync(new RegisterRequest { Username = " neu ", Email = "Neu@Darts-IQ.local", Password = TestUsers.Password });

            Assert.NotNull(created);
            Assert.Equal("neu", created!.Username);
            Assert.Equal("neu@darts-iq.local", created.Email);
            Assert.False(created.IsActivated);
            Assert.Equal(new[] { "User" }, dto.Roles);
            await _uow.ActivationTokens.Received(1).AddAsync(Arg.Any<AccountActivationTokenEntity>(), Arg.Any<CancellationToken>());
            await _mail.Received(1).SendAsync(Arg.Is<EmailMessage>(m => m.To == "neu@darts-iq.local"), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Register_ExistingUser_ThrowsUserAlreadyExists()
        {
            _uow.Users.ExistsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

            var ex = await Assert.ThrowsAsync<AuthException>(() =>
                _sut.RegisterAsync(new RegisterRequest { Username = "testuser", Email = "test@darts-iq.local", Password = TestUsers.Password }));

            Assert.Equal(AuthErrorTypeEnum.UserAlreadyExists, ex.ErrorType);
            await _mail.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
        }

        [Fact]
        public async Task Register_MailFails_StillSucceeds()
        {
            _mail.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("SMTP down")));

            var dto = await _sut.RegisterAsync(new RegisterRequest { Username = "neu", Email = "neu@darts-iq.local", Password = TestUsers.Password });

            Assert.Equal("neu", dto.Username);
            await _uow.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Activate_ValidToken_ActivatesUser()
        {
            var user = TestUsers.Create(activated: false);
            var stored = new AccountActivationTokenEntity { User = user, TokenHash = SecureToken.Hash("tok"), ExpiresAt = DateTime.UtcNow.AddHours(1) };
            _uow.ActivationTokens.GetByTokenHashAsync(stored.TokenHash, Arg.Any<CancellationToken>()).Returns(stored);

            await _sut.ActivateAsync("tok");

            Assert.True(user.IsActivated);
            Assert.NotNull(stored.UsedAt);
        }

        [Theory]
        [InlineData(true, false)]   // bereits benutzt
        [InlineData(false, true)]   // abgelaufen
        public async Task Activate_UsedOrExpiredToken_Throws(bool used, bool expired)
        {
            var stored = new AccountActivationTokenEntity
            {
                User = TestUsers.Create(activated: false),
                TokenHash = SecureToken.Hash("tok"),
                ExpiresAt = expired ? DateTime.UtcNow.AddMinutes(-1) : DateTime.UtcNow.AddHours(1),
                UsedAt = used ? DateTime.UtcNow.AddMinutes(-1) : null
            };
            _uow.ActivationTokens.GetByTokenHashAsync(stored.TokenHash, Arg.Any<CancellationToken>()).Returns(stored);

            var ex = await Assert.ThrowsAsync<AuthException>(() => _sut.ActivateAsync("tok"));
            Assert.Equal(AuthErrorTypeEnum.InvalidActivationToken, ex.ErrorType);
        }

        [Fact]
        public async Task ResendActivation_UnknownEmail_DoesNothing()
        {
            await _sut.ResendActivationAsync("unbekannt@darts-iq.local");

            await _mail.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
            await _uow.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        // ---------- Passwort ändern ----------

        [Fact]
        public async Task ChangePassword_CorrectCurrentPassword_SetsNewPasswordAndRevokesSessions()
        {
            var user = TestUsers.Create();
            var session = new RefreshTokenEntity { UserId = user.Id, TokenHash = "x", ExpiresAt = DateTime.UtcNow.AddDays(1) };
            _uow.Users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
            _uow.RefreshTokens.GetActiveByUserIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(new[] { session });

            await _sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest { CurrentPassword = TestUsers.Password, NewPassword = NewPassword });

            Assert.True(PasswordMatches(user, NewPassword));
            Assert.NotNull(session.RevokedAt);
        }

        [Fact]
        public async Task ChangePassword_WrongCurrentPassword_ThrowsAndKeepsPassword()
        {
            var user = TestUsers.Create();
            _uow.Users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

            var ex = await Assert.ThrowsAsync<AuthException>(() =>
                _sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest { CurrentPassword = "falsch", NewPassword = NewPassword }));

            Assert.Equal(AuthErrorTypeEnum.InvalidCurrentPassword, ex.ErrorType);
            Assert.True(PasswordMatches(user, TestUsers.Password));
        }

        // ---------- Passwort vergessen / zurücksetzen ----------

        [Fact]
        public async Task RequestPasswordReset_KnownEmail_InvalidatesOpenTokensAndSendsMail()
        {
            var user = TestUsers.Create();
            var oldToken = new PasswordResetTokenEntity { User = user, TokenHash = "alt", ExpiresAt = DateTime.UtcNow.AddMinutes(30) };
            _uow.Users.GetByEmailAsync(user.Email, Arg.Any<CancellationToken>()).Returns(user);
            _uow.PasswordResetTokens.GetOpenByUserIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(new[] { oldToken });

            await _sut.RequestPasswordResetAsync(" Test@Darts-IQ.local ");

            Assert.NotNull(oldToken.UsedAt);
            await _uow.PasswordResetTokens.Received(1).AddAsync(Arg.Any<PasswordResetTokenEntity>(), Arg.Any<CancellationToken>());
            await _mail.Received(1).SendAsync(
                Arg.Is<EmailMessage>(m => m.To == user.Email && m.TextBody.Contains("https://test.local/reset?token=")),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task RequestPasswordReset_UnknownEmail_DoesNothing()
        {
            await _sut.RequestPasswordResetAsync("unbekannt@darts-iq.local");

            await _mail.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
        }

        [Fact]
        public async Task ResetPassword_ValidToken_SetsPasswordActivatesAndRevokesSessions()
        {
            var user = TestUsers.Create(activated: false);
            var stored = new PasswordResetTokenEntity { User = user, TokenHash = SecureToken.Hash("reset"), ExpiresAt = DateTime.UtcNow.AddMinutes(30) };
            var session = new RefreshTokenEntity { UserId = user.Id, TokenHash = "x", ExpiresAt = DateTime.UtcNow.AddDays(1) };
            _uow.PasswordResetTokens.GetByTokenHashAsync(stored.TokenHash, Arg.Any<CancellationToken>()).Returns(stored);
            _uow.RefreshTokens.GetActiveByUserIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(new[] { session });

            await _sut.ResetPasswordAsync(new ResetPasswordRequest { Token = "reset", NewPassword = NewPassword });

            Assert.True(PasswordMatches(user, NewPassword));
            Assert.NotNull(stored.UsedAt);
            Assert.True(user.IsActivated);
            Assert.NotNull(session.RevokedAt);
        }

        [Fact]
        public async Task ResetPassword_UsedToken_Throws()
        {
            var stored = new PasswordResetTokenEntity
            {
                User = TestUsers.Create(), TokenHash = SecureToken.Hash("reset"),
                ExpiresAt = DateTime.UtcNow.AddMinutes(30), UsedAt = DateTime.UtcNow
            };
            _uow.PasswordResetTokens.GetByTokenHashAsync(stored.TokenHash, Arg.Any<CancellationToken>()).Returns(stored);

            var ex = await Assert.ThrowsAsync<AuthException>(() =>
                _sut.ResetPasswordAsync(new ResetPasswordRequest { Token = "reset", NewPassword = NewPassword }));

            Assert.Equal(AuthErrorTypeEnum.InvalidPasswordResetToken, ex.ErrorType);
        }
    }
}
