using System.ComponentModel.DataAnnotations;

namespace Logic.Administration
{
    public class ProfileSettings
    {
        public const string SectionName = "Profile";

        [Range(1, 20)]
        public int MaxPictureSizeMb { get; set; } = 5;

        /// <summary>Gültigkeit der vorsignierten Bild-URL.</summary>
        [Range(1, 1440)]
        public int PictureUrlMinutes { get; set; } = 60;

        public long MaxPictureBytes => MaxPictureSizeMb * 1024L * 1024L;
    }
}
