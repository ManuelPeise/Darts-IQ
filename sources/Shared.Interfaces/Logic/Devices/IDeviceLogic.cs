using Shared.Models.External.Device;

namespace Shared.Interfaces.Logic.Devices
{
    /// <summary>
    /// Eingabegeräte: registrieren (Mitglied), anmelden (Gerät mit Geräte-Token), Spieler per Kopplungscode verbinden,
    /// Sitzungen verwalten. Siehe docs/play-concept.md.
    /// </summary>
    public interface IDeviceLogic
    {
        // ---- Mitglied
        Task<RegisterDeviceResponse> RegisterAsync(long userId, RegisterDeviceRequest request, CancellationToken ct = default);
        Task<IReadOnlyList<InputDeviceDto>> GetOwnedAsync(long userId, CancellationToken ct = default);
        Task<InputDeviceDto> RenameAsync(long userId, long deviceId, string name, CancellationToken ct = default);
        Task<InputDeviceDto> SetBlockedAsync(long userId, long deviceId, bool blocked, CancellationToken ct = default);
        Task DeleteAsync(long userId, long deviceId, CancellationToken ct = default);

        /// <summary>Mit dem Gerät verbinden (Code aus dem QR-Code).</summary>
        Task<DeviceSessionDto> PairAsync(long userId, string code, CancellationToken ct = default);

        /// <summary>Eigene aktive Verbindungen.</summary>
        Task<IReadOnlyList<DeviceSessionDto>> GetMySessionsAsync(long userId, CancellationToken ct = default);

        /// <summary>Verbindung vom Handy aus beenden.</summary>
        Task LeaveAsync(long userId, long deviceId, CancellationToken ct = default);

        // ---- Gerät
        /// <summary>Geräte-Token gegen kurzlebiges Zugangstoken tauschen (prüft Sperre).</summary>
        Task<DeviceAuthResponse> AuthenticateAsync(string deviceToken, CancellationToken ct = default);

        /// <summary>Neuer Kopplungscode für den QR-Code (ältere bleiben bis zum Ablauf gültig).</summary>
        Task<PairingCodeDto> CreatePairingCodeAsync(long deviceId, CancellationToken ct = default);

        /// <summary>Aktuell verbundene Spieler.</summary>
        Task<IReadOnlyList<DeviceSessionDto>> GetPlayersAsync(long deviceId, CancellationToken ct = default);

        /// <summary>Spieler am Gerät abmelden.</summary>
        Task EndSessionAsync(long deviceId, long userId, CancellationToken ct = default);
    }
}
