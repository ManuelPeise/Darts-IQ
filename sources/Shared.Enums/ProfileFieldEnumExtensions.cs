namespace Shared.Enums
{
    public static class ProfileFieldEnumExtensions
    {
        /// <summary>Einzelne gesetzte Felder, z. B. [RealName, Country].</summary>
        public static IReadOnlyList<ProfileFieldEnum> ToFieldList(this ProfileFieldEnum fields)
            => Enum.GetValues<ProfileFieldEnum>()
                .Where(f => f != ProfileFieldEnum.None && fields.HasFlag(f))
                .ToList();

        /// <summary>Alle definierten Felder.</summary>
        public static readonly ProfileFieldEnum AllFields =
            Enum.GetValues<ProfileFieldEnum>().Aggregate(ProfileFieldEnum.None, (all, f) => all | f);

        /// <summary>Fasst eine Liste einzelner Felder zu einem Flags-Wert zusammen; unbekannte Bits werden verworfen.</summary>
        public static ProfileFieldEnum ToFlags(this IEnumerable<ProfileFieldEnum>? fields)
            => (fields ?? []).Aggregate(ProfileFieldEnum.None, (all, f) => all | f) & AllFields;
    }
}
