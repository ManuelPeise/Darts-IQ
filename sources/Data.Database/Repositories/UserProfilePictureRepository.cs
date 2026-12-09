using Microsoft.EntityFrameworkCore;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.User;

namespace Data.Database.Repositories
{
    public class UserProfilePictureRepository : Repository<UserProfilePictureEntity>, IUserProfilePictureRepository
    {
        public UserProfilePictureRepository(DartIqContext context) : base(context)
        {
        }

        public Task<UserProfilePictureEntity?> GetByUserIdAsync(long userId, CancellationToken ct = default)
            => DbSet.FirstOrDefaultAsync(p => p.UserId == userId, ct);
    }
}
