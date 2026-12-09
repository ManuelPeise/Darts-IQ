using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.External.Profile
{
    public class UpdateProfileVisibilityRequest
    {
        [Required, EnumDataType(typeof(ProfileVisibilityEnum))]
        public ProfileVisibilityEnum Visibility { get; set; }

        /// <summary>Freigegebene Felder; leer = nichts teilen.</summary>
        public List<ProfileFieldEnum> SharedFields { get; set; } = [];
    }
}
