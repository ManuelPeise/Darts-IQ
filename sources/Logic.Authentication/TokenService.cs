using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Shared.Enums;
using Shared.Interfaces.Logic.Auth;
using Shared.Models.Entities.User;
using Shared.Models.Internal.Auth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Logic.Authentication
{
    public class TokenService : ITokenService
    {
        private readonly JwtSettings _settings;
        private readonly JsonWebTokenHandler _handler = new();

        public TokenService(IOptions<JwtSettings> settings)
        {
            _settings = settings.Value;
        }

        public AccessTokenResult CreateAccessToken(UserEntity user)
        {
            var now = DateTime.UtcNow;
            var expiresAt = now.AddMinutes(_settings.AccessTokenMinutes);
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SigningKey));

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = _settings.Issuer,
                Audience = _settings.Audience,
                IssuedAt = now,
                NotBefore = now,
                Expires = expiresAt,
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
                Subject = new ClaimsIdentity(BuildClaims(user))
            };

            return new AccessTokenResult(_handler.CreateToken(descriptor), expiresAt);
        }

        public AccessTokenResult CreateDeviceAccessToken(long deviceId, string deviceName)
        {
            var now = DateTime.UtcNow;
            var expiresAt = now.AddMinutes(_settings.AccessTokenMinutes);
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SigningKey));

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = _settings.Issuer,
                Audience = _settings.Audience,
                IssuedAt = now,
                NotBefore = now,
                Expires = expiresAt,
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
                Subject = new ClaimsIdentity(
                [
                    new Claim(AuthClaimTypes.DeviceId, deviceId.ToString()),
                    new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                    new Claim(JwtRegisteredClaimNames.Name, deviceName),
                    new Claim(AuthClaimTypes.Role, AuthClaimTypes.DeviceRole)
                ])
            };

            return new AccessTokenResult(_handler.CreateToken(descriptor), expiresAt);
        }

        private static IEnumerable<Claim> BuildClaims(UserEntity user)
        {
            yield return new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString());
            yield return new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString());
            yield return new Claim(JwtRegisteredClaimNames.Name, user.Username);
            yield return new Claim(JwtRegisteredClaimNames.Email, user.Email);

            // Ein role-Claim pro Rolle => [Authorize(Roles = "Admin")] funktioniert direkt.
            foreach (var role in user.Roles.ToRoleNames())
            {
                yield return new Claim(AuthClaimTypes.Role, role);
            }
        }

        public RefreshTokenResult CreateRefreshToken()
        {
            var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
            var expiresAt = DateTime.UtcNow.AddDays(_settings.RefreshTokenDays);
            return new RefreshTokenResult(token, HashToken(token), expiresAt);
        }

        public string HashToken(string token)
            => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
