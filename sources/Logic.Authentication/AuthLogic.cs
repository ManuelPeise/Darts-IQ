using Logic.Shared;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Auth;
using Shared.Models.Entities.User;
using Shared.Models.Internal.Auth;
using Microsoft.AspNetCore.Identity;
using Shared.Models.External.Auth;

namespace Logic.Authentication
{
    public class AuthLogic : ALogicBase, IAuthLogic
    {
        private const string InvalidCredentialsMessage = "Benutzername/E-Mail oder Passwort ist falsch.";
        private const string InvalidRefreshTokenMessage = "Refresh-Token ist ungültig oder abgelaufen.";

        private readonly IUnitOfWork _unitOfWork;
        private readonly ITokenService _tokenService;
        private readonly IPasswordHasher<UserEntity> _passwordHasher;

        public AuthLogic(IUnitOfWork unitOfWork, ITokenService tokenService, IPasswordHasher<UserEntity> passwordHasher)
        {
            _unitOfWork = unitOfWork;
            _tokenService = tokenService;
            _passwordHasher = passwordHasher;
        }

        public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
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
                Email = email
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
            user.LastLoginAt = DateTime.UtcNow;

            await _unitOfWork.Users.AddAsync(user, ct);
            // Erst speichern, damit der User eine Id für den Access-Token hat.
            await _unitOfWork.SaveChangesAsync(ct);

            return await IssueTokensAsync(user, ct);
        }

        public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
        {
            var login = request.UsernameOrEmail.Trim();
            var user = await _unitOfWork.Users.GetByUsernameOrEmailAsync(login, ct);

            if (user == null || !user.IsActive)
            {
                throw new AuthException(AuthErrorTypeEnum.InvalidCredentials, InvalidCredentialsMessage);
            }

            var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
            if (result == PasswordVerificationResult.Failed)
            {
                throw new AuthException(AuthErrorTypeEnum.InvalidCredentials, InvalidCredentialsMessage);
            }

            if (result == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
            }

            user.LastLoginAt = DateTime.UtcNow;

            return await IssueTokensAsync(user, ct);
        }

        public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var stored = await _unitOfWork.RefreshTokens.GetByTokenHashAsync(_tokenService.HashToken(refreshToken), ct);

            if (stored == null)
            {
                throw new AuthException(AuthErrorTypeEnum.InvalidRefreshToken, InvalidRefreshTokenMessage);
            }

            if (stored.RevokedAt != null)
            {
                // Wiederverwendung eines bereits rotierten Tokens => möglicher Diebstahl: alle Tokens sperren.
                if (stored.ReplacedByTokenHash != null)
                {
                    await RevokeAllTokensAsync(stored.UserId, now, ct);
                    await _unitOfWork.SaveChangesAsync(ct);
                }

                throw new AuthException(AuthErrorTypeEnum.InvalidRefreshToken, InvalidRefreshTokenMessage);
            }

            if (stored.IsExpired(now) || !stored.User.IsActive)
            {
                throw new AuthException(AuthErrorTypeEnum.InvalidRefreshToken, InvalidRefreshTokenMessage);
            }

            return await IssueTokensAsync(stored.User, ct, replaces: stored);
        }

        public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
        {
            var stored = await _unitOfWork.RefreshTokens.GetByTokenHashAsync(_tokenService.HashToken(refreshToken), ct);

            if (stored == null || stored.RevokedAt != null)
            {
                return;
            }

            stored.RevokedAt = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync(ct);
        }

        public async Task<UserDto> GetUserAsync(long userId, CancellationToken ct = default)
        {
            var user = await _unitOfWork.Users.GetByIdAsync(userId, ct)
                ?? throw new AuthException(AuthErrorTypeEnum.UserNotFound, "Benutzer nicht gefunden.");

            return ToDto(user);
        }

        /// <summary>Erzeugt Access- und Refresh-Token; ein ggf. ersetztes Token wird im selben SaveChanges gesperrt.</summary>
        private async Task<AuthResponse> IssueTokensAsync(UserEntity user, CancellationToken ct, RefreshTokenEntity? replaces = null)
        {
            var accessToken = _tokenService.CreateAccessToken(user);
            var refreshToken = _tokenService.CreateRefreshToken();

            await _unitOfWork.RefreshTokens.AddAsync(new RefreshTokenEntity
            {
                UserId = user.Id,
                TokenHash = refreshToken.TokenHash,
                ExpiresAt = refreshToken.ExpiresAt
            }, ct);

            if (replaces != null)
            {
                replaces.RevokedAt = DateTime.UtcNow;
                replaces.ReplacedByTokenHash = refreshToken.TokenHash;
            }

            await _unitOfWork.SaveChangesAsync(ct);

            return new AuthResponse
            {
                AccessToken = accessToken.Token,
                AccessTokenExpiresAt = accessToken.ExpiresAt,
                RefreshToken = refreshToken.Token,
                RefreshTokenExpiresAt = refreshToken.ExpiresAt,
                User = ToDto(user)
            };
        }

        private async Task RevokeAllTokensAsync(long userId, DateTime now, CancellationToken ct)
        {
            foreach (var token in await _unitOfWork.RefreshTokens.GetActiveByUserIdAsync(userId, ct))
            {
                token.RevokedAt = now;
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
