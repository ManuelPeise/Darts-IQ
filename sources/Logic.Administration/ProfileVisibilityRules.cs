using Shared.Enums;
using Shared.Models.Entities.User;

namespace Logic.Administration
{
    /// <summary>Zentrale Regeln, wer welches Profil(-feld) sehen darf.</summary>
    public static class ProfileVisibilityRules
    {
        public static bool IsOwner(UserProfileEntity profile, long? viewerUserId)
            => viewerUserId == profile.UserId;

        /// <summary>Darf der Betrachter das Profil überhaupt sehen? Inaktive Konten sind für andere unsichtbar.</summary>
        public static bool CanView(UserProfileEntity profile, long? viewerUserId)
        {
            if (IsOwner(profile, viewerUserId))
            {
                return true;
            }

            if (!profile.User.IsActive)
            {
                return false;
            }

            return profile.Visibility switch
            {
                ProfileVisibilityEnum.Public => true,
                ProfileVisibilityEnum.Members => viewerUserId != null,
                _ => false
            };
        }

        /// <summary>Darf der Betrachter dieses Feld sehen? Der Besitzer sieht alles.</summary>
        public static bool CanSeeField(UserProfileEntity profile, long? viewerUserId, ProfileFieldEnum field)
            => IsOwner(profile, viewerUserId)
               || (CanView(profile, viewerUserId) && profile.SharedFields.HasFlag(field));

        /// <summary>Ist das Profilbild ohne Anmeldung sichtbar (öffentliches Caching erlaubt)?</summary>
        public static bool IsPictureAnonymouslyVisible(UserProfileEntity profile)
            => profile.User.IsActive
               && profile.Visibility == ProfileVisibilityEnum.Public
               && profile.SharedFields.HasFlag(ProfileFieldEnum.ProfilePicture);

        public static int CalculateAge(DateOnly dateOfBirth, DateOnly today)
        {
            var age = today.Year - dateOfBirth.Year;
            if (dateOfBirth > today.AddYears(-age))
            {
                age--;
            }

            return age;
        }
    }
}
