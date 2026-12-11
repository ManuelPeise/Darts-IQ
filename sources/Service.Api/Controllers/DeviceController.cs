using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Shared.Interfaces.Logic.Devices;
using Shared.Models.External.Device;
using Shared.Models.Internal.Auth;

namespace Service.Api.Controllers
{
    /// <summary>
    /// Eingabegeräte (Board-Modus): Mitglieder registrieren Geräte und verbinden sich per QR-Code;
    /// das Gerät meldet sich mit seinem Geräte-Token an, zeigt Kopplungscodes und spielt für verbundene Spieler.
    /// </summary>
    [Authorize]
    public class DeviceController : ApiControllerBase
    {
        private readonly IDeviceLogic _devices;

        public DeviceController(IDeviceLogic devices)
        {
            _devices = devices;
        }

        // ------------------------------------------------------------------ Mitglied

        /// <summary>Gerät registrieren (auf dem Tablet, angemeldet als Besitzer). Das Geräte-Token gibt es nur hier.</summary>
        [HttpPost]
        [ProducesResponseType<RegisterDeviceResponse>(StatusCodes.Status201Created)]
        public Task<IActionResult> Register(RegisterDeviceRequest request, CancellationToken ct)
            => WithUser(async userId => StatusCode(StatusCodes.Status201Created, await _devices.RegisterAsync(userId, request, ct)));

        [HttpGet]
        [ProducesResponseType<IReadOnlyList<InputDeviceDto>>(StatusCodes.Status200OK)]
        public Task<IActionResult> Mine(CancellationToken ct)
            => WithUser(async userId => Ok(await _devices.GetOwnedAsync(userId, ct)));

        [HttpPut("{deviceId:long}")]
        [ProducesResponseType<InputDeviceDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Rename(long deviceId, RenameDeviceRequest request, CancellationToken ct)
            => WithUser(async userId => Ok(await _devices.RenameAsync(userId, deviceId, request.Name, ct)));

        [HttpPost("{deviceId:long}")]
        [ProducesResponseType<InputDeviceDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Block(long deviceId, CancellationToken ct)
            => WithUser(async userId => Ok(await _devices.SetBlockedAsync(userId, deviceId, true, ct)));

        [HttpPost("{deviceId:long}")]
        [ProducesResponseType<InputDeviceDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Unblock(long deviceId, CancellationToken ct)
            => WithUser(async userId => Ok(await _devices.SetBlockedAsync(userId, deviceId, false, ct)));

        [HttpDelete("{deviceId:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public Task<IActionResult> Delete(long deviceId, CancellationToken ct)
            => WithUser(async userId =>
            {
                await _devices.DeleteAsync(userId, deviceId, ct);
                return NoContent();
            });

        /// <summary>Mit dem Gerät verbinden (Code aus dem QR-Code).</summary>
        [HttpPost]
        [EnableRateLimiting(AuthRateLimitPolicy)]
        [ProducesResponseType<DeviceSessionDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Pair(PairRequest request, CancellationToken ct)
            => WithUser(async userId => Ok(await _devices.PairAsync(userId, request.Code, ct)));

        /// <summary>Eigene aktive Verbindungen zu Geräten.</summary>
        [HttpGet]
        [ProducesResponseType<IReadOnlyList<DeviceSessionDto>>(StatusCodes.Status200OK)]
        public Task<IActionResult> MySessions(CancellationToken ct)
            => WithUser(async userId => Ok(await _devices.GetMySessionsAsync(userId, ct)));

        [HttpPost("{deviceId:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public Task<IActionResult> Leave(long deviceId, CancellationToken ct)
            => WithUser(async userId =>
            {
                await _devices.LeaveAsync(userId, deviceId, ct);
                return NoContent();
            });

        // ------------------------------------------------------------------ Gerät

        /// <summary>Geräte-Token gegen kurzlebiges Zugangstoken tauschen.</summary>
        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting(AuthRateLimitPolicy)]
        [ProducesResponseType<DeviceAuthResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public Task<IActionResult> Token(DeviceTokenRequest request, CancellationToken ct)
            => Execute(async () => Ok(await _devices.AuthenticateAsync(request.DeviceToken, ct)));

        /// <summary>Neuer Kopplungscode für den QR-Code.</summary>
        [HttpPost]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<PairingCodeDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> PairingCode(CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _devices.CreatePairingCodeAsync(deviceId, ct)));

        /// <summary>Verbundene Spieler.</summary>
        [HttpGet]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<IReadOnlyList<DeviceSessionDto>>(StatusCodes.Status200OK)]
        public Task<IActionResult> Players(CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _devices.GetPlayersAsync(deviceId, ct)));

        /// <summary>Spieler am Gerät abmelden.</summary>
        [HttpPost("{userId:long}")]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public Task<IActionResult> EndSession(long userId, CancellationToken ct)
            => WithDevice(async deviceId =>
            {
                await _devices.EndSessionAsync(deviceId, userId, ct);
                return NoContent();
            });

        private Task<IActionResult> WithUser(Func<long, Task<IActionResult>> action)
            => Execute(() => CurrentUserId is { } userId
                ? action(userId)
                : Task.FromResult<IActionResult>(Unauthorized()));

        private Task<IActionResult> WithDevice(Func<long, Task<IActionResult>> action)
            => Execute(() => CurrentDeviceId is { } deviceId
                ? action(deviceId)
                : Task.FromResult<IActionResult>(Unauthorized()));
    }
}
