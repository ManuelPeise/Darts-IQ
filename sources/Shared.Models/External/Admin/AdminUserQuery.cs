using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Admin
{
    public class AdminUserQuery
    {
        /// <summary>Teil von Benutzername oder E-Mail.</summary>
        [StringLength(100)]
        public string? Search { get; set; }

        [Range(1, int.MaxValue)]
        public int Page { get; set; } = 1;

        [Range(1, 100)]
        public int PageSize { get; set; } = 25;
    }
}
