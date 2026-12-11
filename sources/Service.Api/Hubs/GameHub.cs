using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.External.Game;
using Shared.Models.Internal.Auth;
using Shared.Models.Internal.Game;

namespace Service.Api.Hubs
{
    /// <summary>Anwesenheit eines Spielers.</summary>
    public sealed record PresenceDto(long UserId, bool IsOnline, DateTime? OfflineSince);

    /// <summary>
    /// Live-Verbindung für Spiele und den Online-Bereich (<c>/hubs/game</c>).
    /// Würfe laufen weiter per REST (idempotent); der Hub verteilt nur Änderungen:
    /// <list type="bullet">
    /// <item><c>GameChanged(GameStateDto)</c> an die Gruppe <c>game-{id}</c> (alle, die das Spiel geöffnet haben)</item>
    /// <item><c>OnlineChanged({ matchId, gameId })</c> an die Gruppe <c>user-{id}</c> (Übersicht neu laden)</item>
    /// <item><c>PresenceChanged(PresenceDto)</c> an die laufenden Online-Spiele des Benutzers</item>
    /// </list>
    /// </summary>
    [Authorize]
    public class GameHub : Hub
    {
        public const string Path = "/hubs/game";

        private readonly IGameLogic _gameLogic;
        private readonly IPresenceTracker _presence;

        public GameHub(IGameLogic gameLogic, IPresenceTracker presence)
        {
            _gameLogic = gameLogic;
            _presence = presence;
        }

        public static string GameGroup(long gameId) => $"game-{gameId}";
        public static string UserGroup(long userId) => $"user-{userId}";
        public static string DeviceGroup(long deviceId) => $"device-{deviceId}";

        private long? UserId => long.TryParse(Context.User?.FindFirst(AuthClaimTypes.UserId)?.Value, out var id) ? id : null;
        private long? DeviceId => long.TryParse(Context.User?.FindFirst(AuthClaimTypes.DeviceId)?.Value, out var id) ? id : null;

        private GameActor Actor => UserId is { } userId ? GameActor.User(userId) : GameActor.Device(DeviceId ?? 0);

        public override async Task OnConnectedAsync()
        {
            if (DeviceId is { } deviceId)
            {
                // Eingabegerät: eigene Gruppe für Kopplungen (DeviceChanged); keine Anwesenheit.
                await Groups.AddToGroupAsync(Context.ConnectionId, DeviceGroup(deviceId));
            }
            else if (UserId is { } userId)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
                if (_presence.Connect(userId, Context.ConnectionId))
                {
                    await BroadcastPresenceAsync(userId);
                }
            }

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (UserId is { } userId && _presence.Disconnect(userId, Context.ConnectionId))
            {
                await BroadcastPresenceAsync(userId);
            }

            await base.OnDisconnectedAsync(exception);
        }

        /// <summary>
        /// Spiel öffnen (nur Ersteller und Teilnehmer). Liefert die Anwesenheit der teilnehmenden Benutzer.
        /// Nach einem Wiederverbinden ruft der Client JoinGame erneut auf und lädt den Stand per REST.
        /// </summary>
        public async Task<IReadOnlyList<PresenceDto>> JoinGame(long gameId)
        {
            GameStateDto state;
            try
            {
                state = await _gameLogic.GetStateAsync(Actor, gameId, Context.ConnectionAborted);
            }
            catch (GameException)
            {
                throw new HubException("Spiel nicht gefunden.");
            }

            await Groups.AddToGroupAsync(Context.ConnectionId, GameGroup(gameId));

            return state.Participants
                .Where(p => p.UserId != null)
                .Select(p => Presence(p.UserId!.Value))
                .ToList();
        }

        public Task LeaveGame(long gameId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, GameGroup(gameId));

        private PresenceDto Presence(long userId)
        {
            var since = _presence.OfflineSince(userId);
            return new PresenceDto(userId, since == null, since);
        }

        private async Task BroadcastPresenceAsync(long userId)
        {
            try
            {
                // Beim Trennen ist ConnectionAborted bereits ausgelöst – daher ohne Token.
                var gameIds = await _gameLogic.GetActiveOnlineGameIdsAsync(userId, CancellationToken.None);
                var presence = Presence(userId);
                foreach (var gameId in gameIds)
                {
                    await Clients.Group(GameGroup(gameId)).SendAsync("PresenceChanged", presence);
                }
            }
            catch
            {
                // "best effort"
            }
        }
    }
}
