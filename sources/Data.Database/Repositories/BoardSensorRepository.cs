using Microsoft.EntityFrameworkCore;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Device;
using Shared.Models.Internal.Device;

namespace Data.Database.Repositories
{
    public class BoardSensorRepository : Repository<BoardSensorEntity>, IBoardSensorRepository
    {
        public BoardSensorRepository(DartIqContext context) : base(context)
        {
        }

        public Task<BoardSensorEntity?> GetWithDeviceAsync(long sensorId, CancellationToken ct = default)
            => DbSet.Include(s => s.Device).FirstOrDefaultAsync(s => s.Id == sensorId, ct);

        public Task<BoardSensorEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
            => DbSet.Include(s => s.Device).FirstOrDefaultAsync(s => s.TokenHash == tokenHash, ct);

        public Task<BoardSensorEntity?> GetByDeviceAsync(long deviceId, CancellationToken ct = default)
            => DbSet.FirstOrDefaultAsync(s => s.DeviceId == deviceId, ct);

        public Task<SensorTarget?> GetTargetAsync(long sensorId, CancellationToken ct = default)
            => DbSet
                .Where(s => s.Id == sensorId && !s.Device.IsBlocked)
                .Select(s => new SensorTarget(s.DeviceId, s.Device.ActiveGameId))
                .FirstOrDefaultAsync(ct);

        public async Task AddPairingCodeAsync(SensorPairingCodeEntity code, CancellationToken ct = default)
            => await Context.Set<SensorPairingCodeEntity>().AddAsync(code, ct);

        public Task<SensorPairingCodeEntity?> GetPairingCodeAsync(string codeHash, CancellationToken ct = default)
            => Context.Set<SensorPairingCodeEntity>().Include(c => c.Device).FirstOrDefaultAsync(c => c.CodeHash == codeHash, ct);
    }
}
