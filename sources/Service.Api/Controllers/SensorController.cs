using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Shared.Interfaces.Logic.Devices;
using Shared.Models.External.Device;
using Shared.Models.External.Game;
using Shared.Models.Internal.Auth;

namespace Service.Api.Controllers
{
    /// <summary>
    /// Kamera am Board (App DartMetrics-Vision): Das Board zeigt einen Code, die App löst ihn ein und meldet danach ihren Zustand.
    /// </summary>
    [Authorize]
    public class SensorController : ApiControllerBase
    {
        private readonly ISensorLogic _sensors;

        public SensorController(ISensorLogic sensors)
        {
            _sensors = sensors;
        }

        // ------------------------------------------------------------------ Board

        /// <summary>Neuer Code für den QR-Code „Kamera koppeln“.</summary>
        [HttpPost]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<PairingCodeDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> PairingCode(CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _sensors.CreatePairingCodeAsync(deviceId, ct)));

        /// <summary>Gekoppelte Kamera und ihr Zustand.</summary>
        [HttpGet]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<SensorStatusDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Status(CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _sensors.GetStatusAsync(deviceId, ct)));

        /// <summary>Kamera vom Board entfernen.</summary>
        [HttpDelete]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public Task<IActionResult> Remove(CancellationToken ct)
            => WithDevice(async deviceId =>
            {
                await _sensors.RemoveAsync(deviceId, ct);
                return NoContent();
            });

        /// <summary>„Scheibe ist leer“ melden, wenn die Kamera das Ende des Ziehens nicht erkennt.</summary>
        [HttpPost]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public Task<IActionResult> EmptyBoard(CancellationToken ct)
            => WithDevice(async deviceId =>
            {
                await _sensors.ReportEmptyBoardAsync(deviceId, ct);
                return NoContent();
            });

        // ------------------------------------------------------------------ Kamera

        /// <summary>Code einlösen. Das Sensor-Token gibt es nur hier; eine bisherige Kamera des Boards wird ersetzt.</summary>
        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting(AuthRateLimitPolicy)]
        [ProducesResponseType<ClaimSensorResponse>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public Task<IActionResult> Claim(ClaimSensorRequest request, CancellationToken ct)
            => Execute(async () => StatusCode(StatusCodes.Status201Created, await _sensors.ClaimAsync(request, ct)));

        /// <summary>Sensor-Token gegen kurzlebiges Zugangstoken tauschen.</summary>
        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting(AuthRateLimitPolicy)]
        [ProducesResponseType<SensorAuthResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public Task<IActionResult> Token(SensorTokenRequest request, CancellationToken ct)
            => Execute(async () => Ok(await _sensors.AuthenticateAsync(request.SensorToken, ct)));

        /// <summary>Neue Ansagen für die App; wartet bis zu 20 s auf die nächste. Direkt danach wieder aufrufen.</summary>
        [HttpGet]
        [Authorize(Roles = AuthClaimTypes.SensorRole)]
        [ProducesResponseType<AnnouncementsDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public Task<IActionResult> Announcements(CancellationToken ct, [FromQuery] long? gameId = null, [FromQuery] int after = 0)
            => WithSensor(async sensorId => Ok(await _sensors.WaitForAnnouncementsAsync(sensorId, gameId, after, ct)));

        /// <summary>Spielstand für die Anzeige der App; wartet bis zu 20 s auf eine Änderung. Direkt danach wieder aufrufen.</summary>
        [HttpGet]
        [Authorize(Roles = AuthClaimTypes.SensorRole)]
        [ProducesResponseType<SensorGameResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public Task<IActionResult> Game(CancellationToken ct, [FromQuery] long? gameId = null, [FromQuery] long? version = null)
            => WithSensor(async sensorId => Ok(await _sensors.WaitForGameAsync(sensorId, gameId, version, ct)));

        /// <summary>Zustand melden (alle 5 s). 401 = Kamera entfernt, ersetzt oder Board gesperrt.</summary>
        [HttpPost]
        [Authorize(Roles = AuthClaimTypes.SensorRole)]
        [ProducesResponseType<SensorHeartbeatResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public Task<IActionResult> Heartbeat(SensorHeartbeatRequest request, CancellationToken ct)
            => WithSensor(async sensorId => Ok(await _sensors.HeartbeatAsync(sensorId, request, ct)));
    }
}
