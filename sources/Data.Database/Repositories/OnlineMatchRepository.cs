using Microsoft.EntityFrameworkCore;
using Shared.Enums;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Online;

namespace Data.Database.Repositories
{
    public class OnlineMatchRepository : Repository<OnlineMatchEntity>, IOnlineMatchRepository
    {
        public OnlineMatchRepository(DartIqContext context) : base(context)
        {
        }

        private IQueryable<OnlineMatchEntity> WithDetails()
            => DbSet
                .Include(m => m.HostUser)
                .Include(m => m.Players).ThenInclude(p => p.User)
                .Include(m => m.Invitations).ThenInclude(i => i.ToUser)
                .AsSplitQuery();

        public Task<OnlineMatchEntity?> GetWithDetailsAsync(long matchId, CancellationToken ct = default)
            => WithDetails().FirstOrDefaultAsync(m => m.Id == matchId, ct);

        public async Task<IReadOnlyList<OnlineMatchEntity>> GetOpenPublicAsync(long excludeUserId, int take, CancellationToken ct = default)
            => await WithDetails()
                .Where(m => m.Status == OnlineMatchStatusEnum.Open && m.IsPublic && m.HostUserId != excludeUserId)
                .OrderByDescending(m => m.CreatedAt)
                .Take(take)
                .ToListAsync(ct);

        public async Task<IReadOnlyList<OnlineMatchEntity>> GetOpenHostedByAsync(long userId, CancellationToken ct = default)
            => await WithDetails()
                .Where(m => m.Status == OnlineMatchStatusEnum.Open && m.HostUserId == userId)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync(ct);
    }
}
