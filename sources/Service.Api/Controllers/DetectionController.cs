using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Interfaces.Logic.Devices;
using Shared.Models.External.Device;
using Shared.Models.Internal.Auth;

namespace Service.Api.Controllers
{
    /// <summary>
    /// Darts der Kamera. Solange sie stecken, sind sie vorläufig und am Board korrigierbar; Ziehen bestätigt – bzw. „Alles stimmt“, wenn das Spiel eine Prüfung verlangt.
    /// 409 = Aufnahme schon bestätigt oder paralleler Zugriff (Kamera: Anfrage unverändert wiederholen, Board: neu laden).
    /// </summary>
    [Authorize]
    public class DetectionController : ApiControllerBase
    {
        private readonly IDetectionLogic _detections;

        public DetectionController(IDetectionLogic detections)
        {
            _detections = detections;
        }

        // ------------------------------------------------------------------ Kamera

        /// <summary>Erkannten Dart melden. Einzeln und der Reihe nach senden; Wiederholungen mit derselben ThrowId sind gefahrlos.</summary>
        [HttpPost]
        [Authorize(Roles = AuthClaimTypes.SensorRole)]
        [ProducesResponseType<DetectedDartResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Dart(DetectedDartRequest request, CancellationToken ct)
            => WithSensor(async sensorId => Ok(await _detections.SubmitAsync(sensorId, request, ct)));

        /// <summary>Scheibe ist leer: Die Aufnahme ist bestätigt.</summary>
        [HttpPost]
        [Authorize(Roles = AuthClaimTypes.SensorRole)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> RoundEnd(RoundEndRequest request, CancellationToken ct)
            => WithSensor(async sensorId =>
            {
                await _detections.EndRoundAsync(sensorId, request.RoundId!.Value, ct);
                return NoContent();
            });

        // ------------------------------------------------------------------ Board

        /// <summary>Spiel, das am Board geöffnet ist (null = keins).</summary>
        [HttpPost]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<CurrentVisitDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> ActiveGame(ActiveGameRequest request, CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _detections.SetActiveGameAsync(deviceId, request.GameId, ct)));

        /// <summary>Laufende Aufnahme.</summary>
        [HttpGet]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<CurrentVisitDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Current(CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _detections.GetCurrentAsync(deviceId, ct)));

        /// <summary>Dart korrigieren oder bestätigen.</summary>
        [HttpPost("{detectionId:long}")]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<CurrentVisitDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Correct(long detectionId, VisitDartRequest request, CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _detections.CorrectAsync(deviceId, detectionId, request, ct)));

        /// <summary>„Kein Dart“: Fehlerkennung entfernen.</summary>
        [HttpPost("{detectionId:long}")]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<CurrentVisitDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Remove(long detectionId, CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _detections.RemoveAsync(deviceId, detectionId, ct)));

        /// <summary>Nicht erkannten Dart nachtragen.</summary>
        [HttpPost("{visitId:long}")]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<CurrentVisitDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Add(long visitId, AddVisitDartRequest request, CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _detections.AddAsync(deviceId, visitId, request, ct)));

        /// <summary>„Alles stimmt“: alle Darts geprüft. Nach dem Ziehen wird die Aufnahme damit gebucht.</summary>
        [HttpPost("{visitId:long}")]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<CurrentVisitDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Confirm(long visitId, CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _detections.ConfirmAsync(deviceId, visitId, ct)));

        /// <summary>„Aufnahme abschließen“, falls die Kamera das Ziehen nicht erkannt hat.</summary>
        [HttpPost("{visitId:long}")]
        [Authorize(Roles = AuthClaimTypes.DeviceRole)]
        [ProducesResponseType<CurrentVisitDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Close(long visitId, CancellationToken ct)
            => WithDevice(async deviceId => Ok(await _detections.CloseAsync(deviceId, visitId, ct)));
    }
}
