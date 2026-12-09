namespace Shared.Interfaces.Services
{
    /// <summary>
    /// Wer ist gerade verbunden (SignalR)? Ein Benutzer kann mehrere Verbindungen haben (Tabs, Geräte).
    /// Im Speicher der API-Instanz – bei mehreren Instanzen wäre ein gemeinsamer Speicher (Redis) nötig.
    /// </summary>
    public interface IPresenceTracker
    {
        /// <summary>Verbindung registrieren. true, wenn der Benutzer dadurch online geworden ist.</summary>
        bool Connect(long userId, string connectionId);

        /// <summary>Verbindung entfernen. true, wenn der Benutzer dadurch offline geworden ist.</summary>
        bool Disconnect(long userId, string connectionId);

        bool IsOnline(long userId);

        /// <summary>
        /// Seit wann der Benutzer getrennt ist; null = verbunden.
        /// Unbekannte Benutzer gelten als getrennt seit dem Start der API.
        /// </summary>
        DateTime? OfflineSince(long userId);
    }
}
