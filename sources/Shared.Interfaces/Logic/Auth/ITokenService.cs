using Shared.Models.Entities.User;
using Shared.Models.Internal.Auth;

namespace Shared.Interfaces.Logic.Auth
{
    public interface ITokenService
    {
        AccessTokenResult CreateAccessToken(UserEntity user);
        RefreshTokenResult CreateRefreshToken();
        string HashToken(string token);
    }
}
