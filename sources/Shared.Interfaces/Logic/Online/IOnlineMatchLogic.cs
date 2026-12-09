using Shared.Models.External.Online;

namespace Shared.Interfaces.Logic.Online
{
    /// <summary>
    /// Online-Spiele vor dem Start: ausschreiben (Einladung/Lobby), beitreten, Einladungen annehmen/ablehnen, abbrechen.
    /// Sind alle Plätze belegt, wird das Spiel über Logic.Game angelegt (Kind = Online).
    /// </summary>
    public interface IOnlineMatchLogic
    {
        Task<OnlineMatchDto> CreateAsync(long userId, CreateOnlineMatchRequest request, CancellationToken ct = default);

        Task<OnlineOverviewDto> GetOverviewAsync(long userId, CancellationToken ct = default);

        /// <summary>Offene, öffentliche Spiele anderer Spieler.</summary>
        Task<IReadOnlyList<OnlineMatchDto>> GetLobbyAsync(long userId, CancellationToken ct = default);

        /// <summary>Für Gastgeber, Mitspieler, Eingeladene und – solange offen – bei öffentlichen Spielen für alle.</summary>
        Task<OnlineMatchDto> GetMatchAsync(long userId, long matchId, CancellationToken ct = default);

        /// <summary>Öffentlichem Spiel beitreten. Volles Spiel startet sofort.</summary>
        Task<OnlineMatchDto> JoinAsync(long userId, long matchId, CancellationToken ct = default);

        Task<OnlineMatchDto> AcceptInvitationAsync(long userId, long invitationId, CancellationToken ct = default);

        Task DeclineInvitationAsync(long userId, long invitationId, CancellationToken ct = default);

        /// <summary>Gastgeber bricht ein noch nicht gestartetes Spiel ab.</summary>
        Task CancelAsync(long userId, long matchId, CancellationToken ct = default);
    }
}
