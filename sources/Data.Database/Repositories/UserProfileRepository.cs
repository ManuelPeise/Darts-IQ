using Microsoft.EntityFrameworkCore;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.User;

namespace Data.Database.Repositories
{
    public class UserProfileRepository : Repository<UserProfileEntity>, IUserProfileRepository
    {
        public UserProfileRepository(DartIqContext context) : base(context)
        {
        }

        public Task<UserProfileEntity?> GetByUserIdAsync(long userId, CancellationToken ct = default)
            => DbSet.Include(p => p.User).FirstOrDefaultAsync(p => p.UserId == userId, ct);
    }
}
