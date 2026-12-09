using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Interfaces.Logic.Online;
using Shared.Models.External.Online;

namespace Service.Api.Controllers
{
    /// <summary>
    /// Online-Spiele vor dem Start: ausschreiben, Lobby, beitreten, Einladungen. Sobald alle Plätze belegt sind,
    /// enthält das Match die GameId – gespielt wird über die Game-Endpunkte (nur eigene Darts).
    /// </summary>
    [Authorize]
    public class OnlineController : ApiControllerBase
    {
        private readonly IOnlineMatchLogic _online;

        public OnlineController(IOnlineMatchLogic online)
        {
            _online = online;
        }

        /// <summary>Spiel ausschreiben – mit Einladung (InviteUsername) und/oder öffentlich in der Lobby.</summary>
        [HttpPost]
        [ProducesResponseType<OnlineMatchDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> Create(CreateOnlineMatchRequest request, CancellationToken ct)
            => WithUser(async userId => StatusCode(StatusCodes.Status201Created, await _online.CreateAsync(userId, request, ct)));

        /// <summary>Eigene wartende Spiele, Einladungen an mich, laufende Online-Spiele.</summary>
        [HttpGet]
        [ProducesResponseType<OnlineOverviewDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Overview(CancellationToken ct)
            => WithUser(async userId => Ok(await _online.GetOverviewAsync(userId, ct)));

        /// <summary>Offene, öffentliche Spiele anderer Spieler.</summary>
        [HttpGet]
        [ProducesResponseType<IReadOnlyList<OnlineMatchDto>>(StatusCodes.Status200OK)]
        public Task<IActionResult> Lobby(CancellationToken ct)
            => WithUser(async userId => Ok(await _online.GetLobbyAsync(userId, ct)));

        [HttpGet("{matchId:long}")]
        [ProducesResponseType<OnlineMatchDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> Match(long matchId, CancellationToken ct)
            => WithUser(async userId => Ok(await _online.GetMatchAsync(userId, matchId, ct)));

        /// <summary>Öffentlichem Spiel beitreten – ist es danach voll, startet es (GameId gesetzt).</summary>
        [HttpPost("{matchId:long}")]
        [ProducesResponseType<OnlineMatchDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Join(long matchId, CancellationToken ct)
            => WithUser(async userId => Ok(await _online.JoinAsync(userId, matchId, ct)));

        /// <summary>Gastgeber bricht ein wartendes Spiel ab.</summary>
        [HttpPost("{matchId:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Cancel(long matchId, CancellationToken ct)
            => WithUser(async userId =>
            {
                await _online.CancelAsync(userId, matchId, ct);
                return NoContent();
            });

        [HttpPost("{invitationId:long}")]
        [ProducesResponseType<OnlineMatchDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> AcceptInvitation(long invitationId, CancellationToken ct)
            => WithUser(async userId => Ok(await _online.AcceptInvitationAsync(userId, invitationId, ct)));

        [HttpPost("{invitationId:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> DeclineInvitation(long invitationId, CancellationToken ct)
            => WithUser(async userId =>
            {
                await _online.DeclineInvitationAsync(userId, invitationId, ct);
                return NoContent();
            });

        private Task<IActionResult> WithUser(Func<long, Task<IActionResult>> action)
            => Execute(() => CurrentUserId is { } userId
                ? action(userId)
                : Task.FromResult<IActionResult>(Unauthorized()));
    }
}
