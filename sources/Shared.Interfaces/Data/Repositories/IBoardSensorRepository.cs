using Shared.Models.Entities.Device;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IBoardSensorRepository : IRepository<BoardSensorEntity>
    {
        /// <summary>Kamera inkl. Board.</summary>
        Task<BoardSensorEntity?> GetWithDeviceAsync(long sensorId, CancellationToken ct = default);

        /// <summary>Kamera inkl. Board.</summary>
        Task<BoardSensorEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);

        Task<BoardSensorEntity?> GetByDeviceAsync(long deviceId, CancellationToken ct = default);

        Task AddPairingCodeAsync(SensorPairingCodeEntity code, CancellationToken ct = default);

        /// <summary>Kopplungscode inkl. Board.</summary>
        Task<SensorPairingCodeEntity?> GetPairingCodeAsync(string codeHash, CancellationToken ct = default);
    }
}
