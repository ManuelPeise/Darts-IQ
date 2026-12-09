using Shared.Models.Entities.User;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IUserProfilePictureRepository : IRepository<UserProfilePictureEntity>
    {
        Task<UserProfilePictureEntity?> GetByUserIdAsync(long userId, CancellationToken ct = default);
    }
}
