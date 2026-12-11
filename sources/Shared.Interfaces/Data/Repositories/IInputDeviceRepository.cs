using Shared.Models.Entities.Device;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IInputDeviceRepository : IRepository<InputDeviceEntity>
    {
        Task<InputDeviceEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);

        /// <summary>Geräte eines Besitzers inkl. Sitzungen.</summary>
        Task<IReadOnlyList<InputDeviceEntity>> GetOwnedAsync(long ownerUserId, CancellationToken ct = default);

        /// <summary>Gerät inkl. Sitzungen und Benutzern.</summary>
        Task<InputDeviceEntity?> GetWithSessionsAsync(long deviceId, CancellationToken ct = default);

        Task AddPairingCodeAsync(DevicePairingCodeEntity code, CancellationToken ct = default);

        /// <summary>Kopplungscode inkl. Gerät.</summary>
        Task<DevicePairingCodeEntity?> GetPairingCodeAsync(string codeHash, CancellationToken ct = default);

        Task AddSessionAsync(InputDeviceSessionEntity session, CancellationToken ct = default);

        /// <summary>Aktive Sitzungen (nicht beendet, letzte Aktivität nach <paramref name="activeSince"/>) eines Geräts inkl. Benutzer.</summary>
        Task<IReadOnlyList<InputDeviceSessionEntity>> GetActiveSessionsAsync(long deviceId, DateTime activeSince, CancellationToken ct = default);

        /// <summary>Aktive Sitzungen eines Benutzers inkl. Gerät.</summary>
        Task<IReadOnlyList<InputDeviceSessionEntity>> GetActiveSessionsForUserAsync(long userId, DateTime activeSince, CancellationToken ct = default);
    }
}
