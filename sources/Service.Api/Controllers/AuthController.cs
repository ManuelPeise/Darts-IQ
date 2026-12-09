using Shared.Interfaces.Logic.Auth;
using Shared.Models.Internal.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Shared.Models.External.Auth;

namespace Service.Api.Controllers
{
    [Authorize]
    public class AuthController : ApiControllerBase
    {
        private readonly IAuthLogic _authLogic;

        public AuthController(IAuthLogic authLogic)
        {
            _authLogic = authLogic;
        }

        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting(AuthRateLimitPolicy)]
        [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
            => Execute(async () => Ok(await _authLogic.LoginAsync(request, ct)));

        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting(AuthRateLimitPolicy)]
        [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public Task<IActionResult> Refresh(RefreshRequest request, CancellationToken ct)
            => Execute(async () => Ok(await _authLogic.RefreshAsync(request.RefreshToken, ct)));

        [HttpPost]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken ct)
        {
            await _authLogic.LogoutAsync(request.RefreshToken, ct);
            return NoContent();
        }

        [HttpGet]
        [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public Task<IActionResult> Me(CancellationToken ct)
            => Execute(async () =>
            {
                if (!long.TryParse(User.FindFirst(AuthClaimTypes.UserId)?.Value, out var userId))
                {
                    return Unauthorized();
                }

                return Ok(await _authLogic.GetUserAsync(userId, ct));
            });

    }
}
