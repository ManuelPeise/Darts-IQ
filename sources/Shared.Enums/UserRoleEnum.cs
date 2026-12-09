namespace Shared.Enums
{
    /// <summary>Rollen als Flags – ein Benutzer kann mehrere Rollen haben (z. B. User | Admin).</summary>
    [Flags]
    public enum UserRoleEnum
    {
        None = 0,
        User = 1 << 0,
        Admin = 1 << 1
    }
}
