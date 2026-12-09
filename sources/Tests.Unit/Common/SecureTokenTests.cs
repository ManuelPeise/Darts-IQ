using Logic.Shared.Security;

namespace Tests.Unit.Common
{
    public class SecureTokenTests
    {
        [Fact]
        public void Create_ReturnsUniqueUrlSafeTokens()
        {
            var tokens = Enumerable.Range(0, 100).Select(_ => SecureToken.Create()).ToList();

            Assert.Equal(100, tokens.Distinct().Count());
            Assert.All(tokens, t => Assert.DoesNotMatch("[+/=]", t));
        }

        [Fact]
        public void Hash_IsDeterministic_AndDiffersFromToken()
        {
            var token = SecureToken.Create();

            Assert.Equal(SecureToken.Hash(token), SecureToken.Hash(token));
            Assert.NotEqual(token, SecureToken.Hash(token));
        }
    }
}
