using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Profile
{
    /// <summary>Ersetzt alle Profilfelder (null = Feld leeren).</summary>
    public class UpdateProfileRequest
    {
        [StringLength(50)]
        public string? DisplayName { get; set; }

        [StringLength(100)]
        public string? FirstName { get; set; }

        [StringLength(100)]
        public string? LastName { get; set; }

        public DateOnly? DateOfBirth { get; set; }

        [RegularExpression("^[A-Z]{2}$", ErrorMessage = "Ländercode im Format ISO 3166-1 alpha-2, z. B. DE.")]
        public string? Country { get; set; }

        [StringLength(500)]
        public string? Bio { get; set; }
    }
}
