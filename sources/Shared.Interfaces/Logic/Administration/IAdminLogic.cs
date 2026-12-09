using Shared.Models.External;
using Shared.Models.External.Admin;

namespace Shared.Interfaces.Logic.Administration
{
    /// <summary>Benutzerverwaltung für Administratoren. <paramref name="actingUserId"/> ist der handelnde Admin.</summary>
    public interface IAdminLogic
    {
        Task<PagedResult<AdminUserDto>> GetUsersAsync(AdminUserQuery query, CancellationToken ct = default);

        Task<AdminUserDto> GetUserAsync(long userId, CancellationToken ct = default);

        /// <summary>Setzt die Rollen. Der letzte aktive Admin und die eigene Admin-Rolle können nicht entzogen werden.</summary>
        Task<AdminUserDto> SetRolesAsync(long actingUserId, long userId, UpdateUserRolesRequest request, CancellationToken ct = default);

        /// <summary>Sperrt ein Konto und meldet alle Sitzungen ab. Man kann sich nicht selbst sperren.</summary>
        Task<AdminUserDto> LockAsync(long actingUserId, long userId, CancellationToken ct = default);

        Task<AdminUserDto> UnlockAsync(long userId, CancellationToken ct = default);

        /// <summary>Bestätigt die E-Mail-Adresse manuell (z. B. wenn die Mail nicht ankommt).</summary>
        Task<AdminUserDto> ActivateAsync(long userId, CancellationToken ct = default);
    }
}
