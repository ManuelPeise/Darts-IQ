namespace Shared.Models.External.Online
{
    /// <summary>Anwesenheit eines Spielers (SignalR: JoinGame, PresenceChanged).</summary>
    public sealed record PresenceDto(long UserId, bool IsOnline, DateTime? OfflineSince);
}
