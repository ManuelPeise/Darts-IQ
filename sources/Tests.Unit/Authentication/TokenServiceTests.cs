using Logic.Authentication;
using Microsoft.IdentityModel.JsonWebTokens;
using Shared.Enums;
using Shared.Models.Internal.Auth;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Authentication
{
    public class TokenServiceTests
    {
        private readonly TokenService _sut = new(TestSettings.Jwt());

        [Fact]
        public void CreateAccessToken_ContainsUserClaims()
        {
            var user = TestUsers.Create(id: 42);

            var jwt = new JsonWebTokenHandler().ReadJsonWebToken(_sut.CreateAccessToken(user).Token);

            Assert.Equal("42", jwt.Subject);
            Assert.Equal("testuser", jwt.GetClaim(AuthClaimTypes.Name).Value);
            Assert.Equal("Darts-IQ-Tests", jwt.Issuer);
        }

        [Fact]
        public void CreateAccessToken_UserAndAdmin_ContainsOneRoleClaimPerRole()
        {
            var user = TestUsers.Create(roles: UserRoleEnum.User | UserRoleEnum.Admin);

            var jwt = new JsonWebTokenHandler().ReadJsonWebToken(_sut.CreateAccessToken(user).Token);
            var roles = jwt.Claims.Where(c => c.Type == AuthClaimTypes.Role).Select(c => c.Value).ToList();

            Assert.Equal(new[] { "User", "Admin" }, roles);
        }

        [Fact]
        public void CreateRefreshToken_HashMatchesHashToken()
        {
            var result = _sut.CreateRefreshToken();

            Assert.Equal(_sut.HashToken(result.Token), result.TokenHash);
            Assert.True(result.ExpiresAt > DateTime.UtcNow.AddDays(6));
        }
    }
}
