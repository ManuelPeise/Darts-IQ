using Logic.Administration;
using Logic.Authentication;
using Microsoft.Extensions.Options;
using Shared.Models.Internal.Account;
using Shared.Models.Internal.Profile;
using Shared.Models.Internal.Auth;

namespace Tests.Unit.TestHelpers
{
    public static class TestSettings
    {
        public static IOptions<JwtSettings> Jwt() => Options.Create(new JwtSettings
        {
            Issuer = "Darts-IQ-Tests",
            Audience = "Darts-IQ-Tests",
            SigningKey = "unit-test-signing-key-with-at-least-32-chars!",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        });

        public static IOptions<ProfileSettings> Profile() => Options.Create(new ProfileSettings
        {
            MaxPictureSizeMb = 5
        });

        public static IOptions<AccountSettings> Account() => Options.Create(new AccountSettings
        {
            ActivationUrl = "https://test.local/activate?token={token}",
            ActivationTokenHours = 24,
            PasswordResetUrl = "https://test.local/reset?token={token}",
            PasswordResetTokenMinutes = 60
        });
    }
}
