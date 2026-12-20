using Shared.Models.External.Device;
using Shared.Models.External.Game;

namespace Shared.Interfaces.Logic.Devices
{
    /// <summary>Kamera am Board: koppeln, anmelden, Zustand melden und anzeigen.</summary>
    public interface ISensorLogic
    {
        // ---- Board
        /// <summary>Neuer Code, mit dem sich eine Kamera koppelt. Ersetzt beim Einlösen eine vorhandene Kamera.</summary>
        Task<PairingCodeDto> CreatePairingCodeAsync(long deviceId, CancellationToken ct = default);

        Task<SensorStatusDto> GetStatusAsync(long deviceId, CancellationToken ct = default);

        /// <summary>Kamera entfernen; ihre Tokens sind sofort ungültig.</summary>
        Task RemoveAsync(long deviceId, CancellationToken ct = default);

        // ---- Kamera
        /// <summary>Kopplungscode gegen ein langlebiges Sensor-Token einlösen.</summary>
        Task<ClaimSensorResponse> ClaimAsync(ClaimSensorRequest request, CancellationToken ct = default);

        /// <summary>Sensor-Token gegen kurzlebiges Zugangstoken tauschen (prüft die Sperre des Boards).</summary>
        Task<SensorAuthResponse> AuthenticateAsync(string sensorToken, CancellationToken ct = default);

        /// <summary>
        /// Ansagen für das Spiel, das am Board geöffnet ist. Wartet bis zu <c>AnnouncementRules.LongPoll</c>, wenn es nichts Neues gibt.
        /// </summary>
        /// <param name="gameId">Spiel aus der letzten Antwort; weicht es ab, beginnt die Zählung neu.</param>
        Task<AnnouncementsDto> WaitForAnnouncementsAsync(long sensorId, long? gameId, int after, CancellationToken ct = default);

        Task<SensorHeartbeatResponse> HeartbeatAsync(long sensorId, SensorHeartbeatRequest request, CancellationToken ct = default);
    }
}
