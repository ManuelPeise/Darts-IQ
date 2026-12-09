using Shared.Enums;
using Shared.Models.Entities.User;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IUserRepository : IRepository<UserEntity>
    {
        Task<UserEntity?> GetByUsernameAsync(string username, CancellationToken ct = default);
        Task<UserEntity?> GetByEmailAsync(string email, CancellationToken ct = default);
        Task<UserEntity?> GetByUsernameOrEmailAsync(string usernameOrEmail, CancellationToken ct = default);
        Task<bool> ExistsAsync(string username, string email, CancellationToken ct = default);

        /// <summary>Seitenweise Suche über Benutzername/E-Mail, sortiert nach Benutzername.</summary>
        Task<(IReadOnlyList<UserEntity> Items, int TotalCount)> SearchAsync(string? search, int skip, int take, CancellationToken ct = default);

        /// <summary>Anzahl aktiver Benutzer, die die Rolle besitzen.</summary>
        Task<int> CountActiveWithRoleAsync(UserRoleEnum role, CancellationToken ct = default);
    }
}
