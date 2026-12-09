using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.External.Admin
{
    public class UpdateUserRolesRequest
    {
        /// <summary>Vollständige neue Rollenliste, z. B. ["User", "Admin"]. Mindestens eine Rolle.</summary>
        [Required, MinLength(1)]
        public List<UserRoleEnum> Roles { get; set; } = [];
    }
}
