using Shared.Models.External.Game;

namespace Shared.Interfaces.Services
{
    /// <summary>
    /// Live-Benachrichtigungen an verbundene Clients (Implementierung: SignalR in Service.Api).
    /// Fehler beim Senden dürfen fachliche Abläufe nie abbrechen – Clients laden bei Bedarf nach.
    /// </summary>
    public interface IGameNotifier
    {
        /// <summary>Neuer Spielstand an alle, die das Spiel geöffnet haben.</summary>
        Task GameChangedAsync(GameStateDto state, CancellationToken ct = default);

        /// <summary>Online-Übersicht der Benutzer hat sich geändert (Einladung, Beitritt, Start, Zugwechsel).</summary>
        Task OnlineChangedAsync(IEnumerable<long> userIds, long? matchId = null, long? gameId = null, CancellationToken ct = default);

        /// <summary>Eingabegerät: verbundene Spieler oder Status geändert (Board-Ansicht neu laden).</summary>
        Task DeviceChangedAsync(long deviceId, CancellationToken ct = default);

        /// <summary>Neue Ansage oder neuer Spielstand für die Kamera-App dieses Boards.</summary>
        Task AnnouncedAsync(long deviceId, CancellationToken ct = default);
    }
}
