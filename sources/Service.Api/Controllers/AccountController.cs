using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Shared.Interfaces.Logic.Administration;
using Shared.Models.External.Account;
using Shared.Models.External.Auth;

namespace Service.Api.Controllers
{
    [AllowAnonymous]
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
        [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
            => Execute(async () => StatusCode(StatusCodes.Status201Created, await _accountLogic.RegisterAsync(request, ct)));

        /// <summary>Ziel des Links in der Aktivierungs-E-Mail.</summary>
        [HttpGet]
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
        [ProducesResponseType(StatusCodes.Status202Accepted)]
        public async Task<IActionResult> ResendActivation(ResendActivationRequest request, CancellationToken ct)
        {
            await _accountLogic.ResendActivationAsync(request.Email, ct);
            return Accepted();
        }
    }
}
