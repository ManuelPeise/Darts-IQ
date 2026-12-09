namespace Shared.Models.Internal.Auth
{
    public record AccessTokenResult(string Token, DateTime ExpiresAt);

    public record RefreshTokenResult(string Token, string TokenHash, DateTime ExpiresAt);
}
