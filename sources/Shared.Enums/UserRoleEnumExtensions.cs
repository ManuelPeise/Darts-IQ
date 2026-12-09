namespace Shared.Enums
{
    public static class UserRoleEnumExtensions
    {
        /// <summary>Alle definierten Rollen.</summary>
        public static readonly UserRoleEnum AllRoles =
            Enum.GetValues<UserRoleEnum>().Aggregate(UserRoleEnum.None, (all, r) => all | r);

        /// <summary>Liefert die Namen aller gesetzten Rollen, z. B. ["User", "Admin"].</summary>
        public static IReadOnlyList<string> ToRoleNames(this UserRoleEnum roles)
            => Enum.GetValues<UserRoleEnum>()
                .Where(r => r != UserRoleEnum.None && roles.HasFlag(r))
                .Select(r => r.ToString())
                .ToList();
    }
}
