using Shared.Models.External.Device;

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

        Task<SensorHeartbeatResponse> HeartbeatAsync(long sensorId, SensorHeartbeatRequest request, CancellationToken ct = default);
    }
}
