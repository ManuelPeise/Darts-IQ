using Shared.Models.External.Auth;

namespace Shared.Interfaces.Logic.Auth
{
    public interface IAuthLogic
    {
        Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
        Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
        Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct = default);
        Task LogoutAsync(string refreshToken, CancellationToken ct = default);
        Task<UserDto> GetUserAsync(long userId, CancellationToken ct = default);
    }
}
