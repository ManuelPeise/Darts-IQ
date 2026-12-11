using Microsoft.EntityFrameworkCore;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Device;

namespace Data.Database.Repositories
{
    public class InputDeviceRepository : Repository<InputDeviceEntity>, IInputDeviceRepository
    {
        public InputDeviceRepository(DartIqContext context) : base(context)
        {
        }

        public Task<InputDeviceEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
            => DbSet.FirstOrDefaultAsync(d => d.TokenHash == tokenHash, ct);

        public async Task<IReadOnlyList<InputDeviceEntity>> GetOwnedAsync(long ownerUserId, CancellationToken ct = default)
            => await DbSet.Include(d => d.Sessions)
                .Where(d => d.OwnerUserId == ownerUserId)
                .OrderBy(d => d.Name)
                .ToListAsync(ct);

        public Task<InputDeviceEntity?> GetWithSessionsAsync(long deviceId, CancellationToken ct = default)
            => DbSet.Include(d => d.Sessions).ThenInclude(s => s.User)
                .AsSplitQuery()
                .FirstOrDefaultAsync(d => d.Id == deviceId, ct);

        public async Task AddPairingCodeAsync(DevicePairingCodeEntity code, CancellationToken ct = default)
            => await Context.Set<DevicePairingCodeEntity>().AddAsync(code, ct);

        public Task<DevicePairingCodeEntity?> GetPairingCodeAsync(string codeHash, CancellationToken ct = default)
            => Context.Set<DevicePairingCodeEntity>().Include(c => c.Device).FirstOrDefaultAsync(c => c.CodeHash == codeHash, ct);

        public async Task AddSessionAsync(InputDeviceSessionEntity session, CancellationToken ct = default)
            => await Context.Set<InputDeviceSessionEntity>().AddAsync(session, ct);

        public async Task<IReadOnlyList<InputDeviceSessionEntity>> GetActiveSessionsAsync(long deviceId, DateTime activeSince, CancellationToken ct = default)
            => await Context.Set<InputDeviceSessionEntity>()
                .Include(s => s.User)
                .Where(s => s.DeviceId == deviceId && s.EndedAt == null && s.LastActivityAt > activeSince)
                .OrderBy(s => s.StartedAt)
                .ToListAsync(ct);

        public async Task<IReadOnlyList<InputDeviceSessionEntity>> GetActiveSessionsForUserAsync(long userId, DateTime activeSince, CancellationToken ct = default)
            => await Context.Set<InputDeviceSessionEntity>()
                .Include(s => s.Device)
                .Where(s => s.UserId == userId && s.EndedAt == null && s.LastActivityAt > activeSince && !s.Device.IsBlocked)
                .OrderByDescending(s => s.LastActivityAt)
                .ToListAsync(ct);
    }
}
