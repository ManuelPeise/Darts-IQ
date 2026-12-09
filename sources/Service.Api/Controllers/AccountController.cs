using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Shared.Interfaces.Logic.Administration;
using Shared.Models.External.Account;
using Shared.Models.External.Auth;

namespace Service.Api.Controllers
{
    [EnableRateLimiting(AuthRateLimitPolicy)]
    public class AccountController : ApiControllerBase
    {
        private readonly IAccountLogic _accountLogic;

        public AccountController(IAccountLogic accountLogic)
        {
            _accountLogic = accountLogic;
        }

        /// <summary>Legt einen Account an und sendet die Aktivierungs-E-Mail.</summary>
        [HttpPost]
        [AllowAnonymous]
        [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
            => Execute(async () => StatusCode(StatusCodes.Status201Created, await _accountLogic.RegisterAsync(request, ct)));

        /// <summary>Ziel des Links in der Aktivierungs-E-Mail.</summary>
        [HttpGet]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public Task<IActionResult> Activate([FromQuery] ActivateAccountRequest request, CancellationToken ct)
            => Execute(async () =>
            {
                await _accountLogic.ActivateAsync(request.Token, ct);
                return Ok(new { message = "Account wurde aktiviert. Du kannst dich jetzt anmelden." });
            });

        /// <summary>Sendet einen neuen Aktivierungslink. Antwortet immer mit 202.</summary>
        [HttpPost]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status202Accepted)]
        public async Task<IActionResult> ResendActivation(ResendActivationRequest request, CancellationToken ct)
        {
            await _accountLogic.ResendActivationAsync(request.Email, ct);
            return Accepted();
        }

        /// <summary>Ändert das Passwort des angemeldeten Benutzers. Alle Sitzungen werden abgemeldet.</summary>
        [HttpPost]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
            => Execute(async () =>
            {
                if (CurrentUserId is not { } userId)
                {
                    return Unauthorized();
                }

                await _accountLogic.ChangePasswordAsync(userId, request, ct);
                return NoContent();
            });

        /// <summary>Sendet einen Link zum Zurücksetzen des Passworts. Antwortet immer mit 202.</summary>
        [HttpPost]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status202Accepted)]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
        {
            await _accountLogic.RequestPasswordResetAsync(request.Email, ct);
            return Accepted();
        }

        /// <summary>Setzt ein neues Passwort über den Token aus der E-Mail. Alle Sitzungen werden abgemeldet.</summary>
        [HttpPost]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
            => Execute(async () =>
            {
                await _accountLogic.ResetPasswordAsync(request, ct);
                return NoContent();
            });
    }
}
