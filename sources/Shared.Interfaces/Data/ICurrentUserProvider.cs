namespace Shared.Interfaces.Data
{
    /// <summary>Liefert den Namen des aktuell angemeldeten Benutzers für die Audit-Felder.</summary>
    public interface ICurrentUserProvider
    {
        /// <summary>Benutzername oder "system", wenn niemand angemeldet ist.</summary>
        string CurrentUserName { get; }
    }
}
