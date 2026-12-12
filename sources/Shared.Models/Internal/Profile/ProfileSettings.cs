using System.ComponentModel.DataAnnotations;

namespace Shared.Models.Internal.Profile
{
    public class ProfileSettings
    {
        public const string SectionName = "Profile";

        /// <summary>Maximale Größe der hochgeladenen Datei (vor der Verarbeitung).</summary>
        [Range(1, 20)]
        public int MaxPictureSizeMb { get; set; } = 5;

        public long MaxPictureBytes => MaxPictureSizeMb * 1024L * 1024L;
    }
}
