using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Enums;
using Shared.Interfaces.Logic.Administration;
using Shared.Models.External;
using Shared.Models.External.Admin;

namespace Service.Api.Controllers
{
    /// <summary>Benutzerverwaltung – nur für Administratoren.</summary>
    [Authorize(Roles = nameof(UserRoleEnum.Admin))]
    public class AdminController : ApiControllerBase
    {
        private readonly IAdminLogic _adminLogic;

        public AdminController(IAdminLogic adminLogic)
        {
            _adminLogic = adminLogic;
        }

        /// <summary>Benutzerliste mit Suche (Benutzername/E-Mail) und Seiten.</summary>
        [HttpGet]
        [ProducesResponseType<PagedResult<AdminUserDto>>(StatusCodes.Status200OK)]
        public Task<IActionResult> Users([FromQuery] AdminUserQuery query, CancellationToken ct)
            => Execute(async () => Ok(await _adminLogic.GetUsersAsync(query, ct)));

        /// <summary>Einzelner Benutzer.</summary>
        [HttpGet("{userId:long}")]
        [ActionName("User")]
        [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> GetUser(long userId, CancellationToken ct)
            => Execute(async () => Ok(await _adminLogic.GetUserAsync(userId, ct)));

        /// <summary>Setzt die Rollen (vollständige Liste). Bestehende Sitzungen des Benutzers werden beendet.</summary>
        [HttpPut("{userId:long}")]
        [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Roles(long userId, UpdateUserRolesRequest request, CancellationToken ct)
            => WithAdmin(adminId => _adminLogic.SetRolesAsync(adminId, userId, request, ct));

        /// <summary>Sperrt das Konto und beendet alle Sitzungen.</summary>
        [HttpPost("{userId:long}")]
        [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Lock(long userId, CancellationToken ct)
            => WithAdmin(adminId => _adminLogic.LockAsync(adminId, userId, ct));

        /// <summary>Entsperrt das Konto.</summary>
        [HttpPost("{userId:long}")]
        [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Unlock(long userId, CancellationToken ct)
            => Execute(async () => Ok(await _adminLogic.UnlockAsync(userId, ct)));

        /// <summary>Bestätigt die E-Mail-Adresse manuell.</summary>
        [HttpPost("{userId:long}")]
        [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Activate(long userId, CancellationToken ct)
            => Execute(async () => Ok(await _adminLogic.ActivateAsync(userId, ct)));

        private Task<IActionResult> WithAdmin(Func<long, Task<AdminUserDto>> action)
            => Execute(async () => CurrentUserId is { } adminId
                ? Ok(await action(adminId))
                : (IActionResult)Unauthorized());
    }
}
