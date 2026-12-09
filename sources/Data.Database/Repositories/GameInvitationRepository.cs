using Microsoft.EntityFrameworkCore;
using Shared.Enums;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Online;

namespace Data.Database.Repositories
{
    public class GameInvitationRepository : Repository<GameInvitationEntity>, IGameInvitationRepository
    {
        public GameInvitationRepository(DartIqContext context) : base(context)
        {
        }

        public Task<GameInvitationEntity?> GetWithDetailsAsync(long invitationId, CancellationToken ct = default)
            => DbSet
                .Include(i => i.FromUser)
                .Include(i => i.Match).ThenInclude(m => m.HostUser)
                .Include(i => i.Match).ThenInclude(m => m.Players).ThenInclude(p => p.User)
                .Include(i => i.Match).ThenInclude(m => m.Invitations)
                .AsSplitQuery()
                .FirstOrDefaultAsync(i => i.Id == invitationId, ct);

        public async Task<IReadOnlyList<GameInvitationEntity>> GetPendingForUserAsync(long userId, DateTime now, CancellationToken ct = default)
            => await DbSet
                .Include(i => i.FromUser)
                .Include(i => i.Match)
                .Where(i => i.ToUserId == userId
                            && i.Status == InvitationStatusEnum.Pending
                            && i.ExpiresAt > now
                            && i.Match.Status == OnlineMatchStatusEnum.Open)
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync(ct);
    }
}
