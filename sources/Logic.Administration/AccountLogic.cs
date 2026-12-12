using Logic.Shared;
using Logic.Shared.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Administration;
using Shared.Interfaces.Services;
using Shared.Models.Entities.User;
using Shared.Models.External.Account;
using Shared.Models.External.Auth;
using Shared.Models.Internal.Auth;
using Shared.Models.Internal.Mail;
using Shared.Models.Internal.Account;

namespace Logic.Administration
{
    public class AccountLogic : ALogicBase, IAccountLogic
    {
        private const string InvalidActivationTokenMessage = "Der Aktivierungslink ist ungültig oder abgelaufen.";
        private const string InvalidPasswordResetTokenMessage = "Der Link zum Zurücksetzen ist ungültig oder abgelaufen.";

        private readonly IUnitOfWork _unitOfWork;
        private readonly IPasswordHasher<UserEntity> _passwordHasher;
        private readonly IEmailSender _emailSender;
        private readonly AccountSettings _settings;
        private readonly ILogger<AccountLogic> _logger;

        public AccountLogic(
            IUnitOfWork unitOfWork,
            IPasswordHasher<UserEntity> passwordHasher,
            IEmailSender emailSender,
            IOptions<AccountSettings> settings,
            ILogger<AccountLogic> logger)
        {
            _unitOfWork = unitOfWork;
            _passwordHasher = passwordHasher;
            _emailSender = emailSender;
            _settings = settings.Value;
            _logger = logger;
        }

        public async Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
        {
            var username = request.Username.Trim();
            var email = request.Email.Trim().ToLowerInvariant();

            if (await _unitOfWork.Users.ExistsAsync(username, email, ct))
            {
                throw new AuthException(AuthErrorTypeEnum.UserAlreadyExists, "Benutzername oder E-Mail ist bereits vergeben.");
            }

            var user = new UserEntity
            {
                Username = username,
                Email = email,
                Roles = UserRoleEnum.User,
                Profile = new UserProfileEntity { DisplayName = username }
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

            await _unitOfWork.Users.AddAsync(user, ct);
            var token = await AddActivationTokenAsync(user, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            await TrySendActivationMailAsync(user, token, ct);

            return ToDto(user);
        }

        public async Task ActivateAsync(string token, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var stored = await _unitOfWork.ActivationTokens.GetByTokenHashAsync(SecureToken.Hash(token), ct);

            if (stored == null || !stored.IsValid(now))
            {
                throw new AuthException(AuthErrorTypeEnum.InvalidActivationToken, InvalidActivationTokenMessage);
            }

            stored.UsedAt = now;
            stored.User.ActivatedAt ??= now;

            await _unitOfWork.SaveChangesAsync(ct);
        }

        public async Task ResendActivationAsync(string email, CancellationToken ct = default)
        {
            var user = await _unitOfWork.Users.GetByEmailAsync(email.Trim().ToLowerInvariant(), ct);

            // Keine Rückmeldung, ob die Adresse existiert oder schon aktiviert ist (User-Enumeration).
            if (user == null || user.IsActivated || !user.IsActive)
            {
                return;
            }

            var now = DateTime.UtcNow;
            foreach (var open in await _unitOfWork.ActivationTokens.GetOpenByUserIdAsync(user.Id, ct))
            {
                open.UsedAt = now;
            }

            var token = await AddActivationTokenAsync(user, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            await TrySendActivationMailAsync(user, token, ct);
        }

        public async Task ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken ct = default)
        {
            var user = await _unitOfWork.Users.GetByIdAsync(userId, ct)
                ?? throw new AuthException(AuthErrorTypeEnum.UserNotFound, "Benutzer nicht gefunden.");

            if (_passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
            {
                throw new AuthException(AuthErrorTypeEnum.InvalidCurrentPassword, "Das aktuelle Passwort ist falsch.");
            }

            await SetNewPasswordAsync(user, request.NewPassword, DateTime.UtcNow, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        public async Task RequestPasswordResetAsync(string email, CancellationToken ct = default)
        {
            var user = await _unitOfWork.Users.GetByEmailAsync(email.Trim().ToLowerInvariant(), ct);

            // Keine Rückmeldung, ob die Adresse existiert (User-Enumeration).
            if (user == null || !user.IsActive)
            {
                return;
            }

            var now = DateTime.UtcNow;
            foreach (var open in await _unitOfWork.PasswordResetTokens.GetOpenByUserIdAsync(user.Id, ct))
            {
                open.UsedAt = now;
            }

            var token = SecureToken.Create();
            await _unitOfWork.PasswordResetTokens.AddAsync(new PasswordResetTokenEntity
            {
                User = user,
                TokenHash = SecureToken.Hash(token),
                ExpiresAt = now.AddMinutes(_settings.PasswordResetTokenMinutes)
            }, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var link = _settings.PasswordResetUrl.Replace("{token}", Uri.EscapeDataString(token));
            var message = PasswordResetMailTemplate.Create(user.Email, user.Username, link, _settings.PasswordResetTokenMinutes);
            await TrySendAsync(message, user.Id, ct);
        }

        public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var stored = await _unitOfWork.PasswordResetTokens.GetByTokenHashAsync(SecureToken.Hash(request.Token), ct);

            if (stored == null || !stored.IsValid(now) || !stored.User.IsActive)
            {
                throw new AuthException(AuthErrorTypeEnum.InvalidPasswordResetToken, InvalidPasswordResetTokenMessage);
            }

            stored.UsedAt = now;

            // Wer den Link aus der E-Mail nutzt, hat die Adresse bestätigt.
            stored.User.ActivatedAt ??= now;

            await SetNewPasswordAsync(stored.User, request.NewPassword, now, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        /// <summary>Setzt den neuen Hash und sperrt alle Refresh-Tokens (Abmeldung aller Sitzungen).</summary>
        private async Task SetNewPasswordAsync(UserEntity user, string newPassword, DateTime now, CancellationToken ct)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);

            foreach (var token in await _unitOfWork.RefreshTokens.GetActiveByUserIdAsync(user.Id, ct))
            {
                token.RevokedAt = now;
            }
        }

        private async Task<string> AddActivationTokenAsync(UserEntity user, CancellationToken ct)
        {
            var token = SecureToken.Create();

            await _unitOfWork.ActivationTokens.AddAsync(new AccountActivationTokenEntity
            {
                User = user,
                TokenHash = SecureToken.Hash(token),
                ExpiresAt = DateTime.UtcNow.AddHours(_settings.ActivationTokenHours)
            }, ct);

            return token;
        }

        private Task TrySendActivationMailAsync(UserEntity user, string token, CancellationToken ct)
        {
            var link = _settings.ActivationUrl.Replace("{token}", Uri.EscapeDataString(token));
            var message = ActivationMailTemplate.Create(user.Email, user.Username, link, _settings.ActivationTokenHours);
            return TrySendAsync(message, user.Id, ct);
        }

        /// <summary>
        /// Ein Fehler beim Versand macht die Aktion nicht rückgängig –
        /// der Benutzer kann sich jederzeit einen neuen Link schicken lassen.
        /// </summary>
        private async Task TrySendAsync(EmailMessage message, long userId, CancellationToken ct)
        {
            try
            {
                await _emailSender.SendAsync(message, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "E-Mail \"{Subject}\" an User {UserId} konnte nicht gesendet werden.", message.Subject, userId);
            }
        }

        private static UserDto ToDto(UserEntity user) => new()
        {
            Id = user.Id,
            Username = user.Username,
            Email = user.Email,
            Roles = user.Roles.ToRoleNames()
        };
    }
}
