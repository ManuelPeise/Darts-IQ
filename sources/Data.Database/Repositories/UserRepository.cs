using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.User;
using Microsoft.EntityFrameworkCore;

namespace Data.Database.Repositories
{
    public class UserRepository : Repository<UserEntity>, IUserRepository
    {
        public UserRepository(DartIqContext context) : base(context)
        {
        }

        public Task<UserEntity?> GetByUsernameAsync(string username, CancellationToken ct = default)
            => DbSet.FirstOrDefaultAsync(u => u.Username == username, ct);

        public Task<UserEntity?> GetByEmailAsync(string email, CancellationToken ct = default)
            => DbSet.FirstOrDefaultAsync(u => u.Email == email, ct);

        public Task<UserEntity?> GetByUsernameOrEmailAsync(string usernameOrEmail, CancellationToken ct = default)
            => DbSet.FirstOrDefaultAsync(u => u.Username == usernameOrEmail || u.Email == usernameOrEmail, ct);

        public Task<bool> ExistsAsync(string username, string email, CancellationToken ct = default)
            => DbSet.AnyAsync(u => u.Username == username || u.Email == email, ct);
    }
}
