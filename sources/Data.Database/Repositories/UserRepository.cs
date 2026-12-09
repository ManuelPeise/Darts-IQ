using Shared.Interfaces.Data.Repositories;
using Shared.Enums;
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

        public async Task<(IReadOnlyList<UserEntity> Items, int TotalCount)> SearchAsync(string? search, int skip, int take, CancellationToken ct = default)
        {
            var query = DbSet.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(u => u.Username.Contains(term) || u.Email.Contains(term));
            }

            var total = await query.CountAsync(ct);
            var items = await query
                .OrderBy(u => u.Username)
                .Skip(skip)
                .Take(take)
                .ToListAsync(ct);

            return (items, total);
        }

        public Task<int> CountActiveWithRoleAsync(UserRoleEnum role, CancellationToken ct = default)
            => DbSet.CountAsync(u => u.IsActive && (u.Roles & role) == role, ct);
    }
}
