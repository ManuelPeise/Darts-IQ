using Logic.Shared;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Administration;
using Shared.Models.Entities.User;
using Shared.Models.External;
using Shared.Models.External.Admin;
using Shared.Models.Internal.Admin;

namespace Logic.Administration
{
    public class AdminLogic : ALogicBase, IAdminLogic
    {
        private readonly IUnitOfWork _unitOfWork;

        public AdminLogic(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<PagedResult<AdminUserDto>> GetUsersAsync(AdminUserQuery query, CancellationToken ct = default)
        {
            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, 100);

            var (items, total) = await _unitOfWork.Users.SearchAsync(query.Search, (page - 1) * pageSize, pageSize, ct);

            return new PagedResult<AdminUserDto>
            {
                Items = items.Select(ToDto).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = total
            };
        }

        public async Task<AdminUserDto> GetUserAsync(long userId, CancellationToken ct = default)
            => ToDto(await GetUserOrThrowAsync(userId, ct));

        public async Task<AdminUserDto> SetRolesAsync(long actingUserId, long userId, UpdateUserRolesRequest request, CancellationToken ct = default)
        {
            var roles = request.Roles.Aggregate(UserRoleEnum.None, (all, r) => all | r) & UserRoleEnumExtensions.AllRoles;
            if (roles == UserRoleEnum.None)
            {
                throw new AdminException(AdminErrorTypeEnum.InvalidRoles, "Ein Benutzer braucht mindestens eine Rolle.");
            }

            var user = await GetUserOrThrowAsync(userId, ct);
            var removesAdmin = user.Roles.HasFlag(UserRoleEnum.Admin) && !roles.HasFlag(UserRoleEnum.Admin);

            if (removesAdmin)
            {
                if (userId == actingUserId)
                {
                    throw new AdminException(AdminErrorTypeEnum.CannotModifySelf, "Du kannst dir die Admin-Rolle nicht selbst entziehen.");
                }

                await EnsureNotLastActiveAdminAsync(user, ct);
            }

            if (user.Roles != roles)
            {
                user.Roles = roles;
                // Neue Rollen gelten ab dem nächsten Token; bestehende Sitzungen beenden, damit das sofort greift.
                await RevokeSessionsAsync(user.Id, ct);
                await _unitOfWork.SaveChangesAsync(ct);
            }

            return ToDto(user);
        }

        public async Task<AdminUserDto> LockAsync(long actingUserId, long userId, CancellationToken ct = default)
        {
            if (userId == actingUserId)
            {
                throw new AdminException(AdminErrorTypeEnum.CannotModifySelf, "Du kannst dich nicht selbst sperren.");
            }

            var user = await GetUserOrThrowAsync(userId, ct);
            if (!user.IsActive)
            {
                return ToDto(user);
            }

            if (user.Roles.HasFlag(UserRoleEnum.Admin))
            {
                await EnsureNotLastActiveAdminAsync(user, ct);
            }

            user.IsActive = false;
            await RevokeSessionsAsync(user.Id, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return ToDto(user);
        }

        public async Task<AdminUserDto> UnlockAsync(long userId, CancellationToken ct = default)
        {
            var user = await GetUserOrThrowAsync(userId, ct);
            if (!user.IsActive)
            {
                user.IsActive = true;
                await _unitOfWork.SaveChangesAsync(ct);
            }

            return ToDto(user);
        }

        public async Task<AdminUserDto> ActivateAsync(long userId, CancellationToken ct = default)
        {
            var user = await GetUserOrThrowAsync(userId, ct);
            if (!user.IsActivated)
            {
                var now = DateTime.UtcNow;
                user.ActivatedAt = now;

                foreach (var token in await _unitOfWork.ActivationTokens.GetOpenByUserIdAsync(user.Id, ct))
                {
                    token.UsedAt = now;
                }

                await _unitOfWork.SaveChangesAsync(ct);
            }

            return ToDto(user);
        }

        private async Task<UserEntity> GetUserOrThrowAsync(long userId, CancellationToken ct)
            => await _unitOfWork.Users.GetByIdAsync(userId, ct)
               ?? throw new AdminException(AdminErrorTypeEnum.UserNotFound, "Benutzer nicht gefunden.");

        private async Task EnsureNotLastActiveAdminAsync(UserEntity user, CancellationToken ct)
        {
            if (user.IsActive && await _unitOfWork.Users.CountActiveWithRoleAsync(UserRoleEnum.Admin, ct) <= 1)
            {
                throw new AdminException(AdminErrorTypeEnum.LastAdmin, "Der letzte aktive Administrator kann nicht entfernt oder gesperrt werden.");
            }
        }

        private async Task RevokeSessionsAsync(long userId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            foreach (var token in await _unitOfWork.RefreshTokens.GetActiveByUserIdAsync(userId, ct))
            {
                token.RevokedAt = now;
            }
        }

        private static AdminUserDto ToDto(UserEntity user) => new()
        {
            Id = user.Id,
            Username = user.Username,
            Email = user.Email,
            Roles = user.Roles.ToRoleNames(),
            IsActive = user.IsActive,
            IsActivated = user.IsActivated,
            CreatedAt = user.CreatedAt,
            LastLoginAt = user.LastLoginAt
        };
    }
}
