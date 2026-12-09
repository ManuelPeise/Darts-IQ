using Shared.Models.Entities.User;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IUserRepository : IRepository<UserEntity>
    {
        Task<UserEntity?> GetByUsernameAsync(string username, CancellationToken ct = default);
        Task<UserEntity?> GetByEmailAsync(string email, CancellationToken ct = default);
        Task<UserEntity?> GetByUsernameOrEmailAsync(string usernameOrEmail, CancellationToken ct = default);
        Task<bool> ExistsAsync(string username, string email, CancellationToken ct = default);
    }
}
