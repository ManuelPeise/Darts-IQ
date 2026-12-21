using Shared.Models.External.Device;

namespace Shared.Interfaces.Logic.Devices
{
    /// <summary>
    /// Darts der Kamera einem Spiel zuordnen. Grundregel: Solange die Darts stecken, sind sie vorläufig und korrigierbar;
    /// Ziehen bestätigt die Aufnahme – außer das Spiel verlangt eine Prüfung (<c>DetectionReview</c>), dann erst „Alles stimmt“.
    /// </summary>
    public interface IDetectionLogic
    {
        // ---- Kamera
        Task<DetectedDartResponse> SubmitAsync(long sensorId, DetectedDartRequest request, CancellationToken ct = default);

        /// <summary>Scheibe ist leer.</summary>
        Task EndRoundAsync(long sensorId, Guid roundId, CancellationToken ct = default);

        /// <summary>Darts zählen, die während eines Bot-Zugs geworfen wurden. Nach dem letzten Dart des Bots aufrufen.</summary>
        Task ResumeAsync(long deviceId, CancellationToken ct = default);

        // ---- Board
        /// <summary>Spiel, für das die Kamera zählt. Ein Wechsel verwirft eine noch offene Aufnahme.</summary>
        Task<CurrentVisitDto> SetActiveGameAsync(long deviceId, long? gameId, CancellationToken ct = default);

        Task<CurrentVisitDto> GetCurrentAsync(long deviceId, CancellationToken ct = default);

        /// <summary>Feld eines Darts ändern oder mit demselben Feld bestätigen (auch: verspäteten Dart übernehmen).</summary>
        Task<CurrentVisitDto> CorrectAsync(long deviceId, long detectionId, VisitDartRequest request, CancellationToken ct = default);

        /// <summary>„Kein Dart“.</summary>
        Task<CurrentVisitDto> RemoveAsync(long deviceId, long detectionId, CancellationToken ct = default);

        /// <summary>Nicht erkannten Dart nachtragen – auch nach dem Ziehen, solange welche fehlen.</summary>
        Task<CurrentVisitDto> AddAsync(long deviceId, long visitId, AddVisitDartRequest request, CancellationToken ct = default);

        /// <summary>„Alles stimmt“: alle Darts der Aufnahme als geprüft markieren (auch schon vor dem Ziehen).</summary>
        Task<CurrentVisitDto> ConfirmAsync(long deviceId, long visitId, CancellationToken ct = default);

        /// <summary>„Aufnahme abschließen“: wie Ziehen, falls die Kamera es nicht erkannt hat.</summary>
        Task<CurrentVisitDto> CloseAsync(long deviceId, long visitId, CancellationToken ct = default);
    }
}
