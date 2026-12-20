using Microsoft.AspNetCore.SignalR;
using Shared.Interfaces.Services;
using Shared.Models.External.Game;

namespace Service.Api.Hubs
{
    /// <summary><see cref="IGameNotifier"/> über den <see cref="GameHub"/>.</summary>
    public sealed class SignalRGameNotifier : IGameNotifier
    {
        private readonly IHubContext<GameHub> _hub;

        private readonly IAnnouncementSignal _announcements;

        public SignalRGameNotifier(IHubContext<GameHub> hub, IAnnouncementSignal announcements)
        {
            _hub = hub;
            _announcements = announcements;
        }

        public Task GameChangedAsync(GameStateDto state, CancellationToken ct = default)
            => _hub.Clients.Group(GameHub.GameGroup(state.GameId)).SendAsync("GameChanged", state, ct);

        public Task DeviceChangedAsync(long deviceId, CancellationToken ct = default)
            => _hub.Clients.Group(GameHub.DeviceGroup(deviceId)).SendAsync("DeviceChanged", new { deviceId }, ct);

        public Task AnnouncedAsync(long deviceId, CancellationToken ct = default)
        {
            _announcements.Pulse(deviceId);
            return Task.CompletedTask;
        }

        public Task OnlineChangedAsync(IEnumerable<long> userIds, long? matchId = null, long? gameId = null, CancellationToken ct = default)
        {
            var groups = userIds.Distinct().Select(GameHub.UserGroup).ToList();
            return groups.Count == 0
                ? Task.CompletedTask
                : _hub.Clients.Groups(groups).SendAsync("OnlineChanged", new { matchId, gameId }, ct);
        }
    }
}
