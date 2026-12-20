using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Enums;
using Shared.Interfaces.Logic.Devices;
using Shared.Interfaces.Logic.Game;
using Shared.Models.External;
using Shared.Models.External.Game;
using Shared.Models.Internal.Game;

namespace Service.Api.Controllers
{
    /// <summary>
    /// Lokale Spiele. Würfe/Undo/Redo/Bot: 200 = übernommen oder Duplikat, 422 = abgelehnt (Grund im Body),
    /// 409 = Konflikt (Version veraltet → Spielstand im Body bzw. neu laden).
    /// </summary>
    [Authorize]
    public class GameController : ApiControllerBase
    {
        private readonly IGameLogic _gameLogic;
        private readonly IDetectionLogic _detections;

        public GameController(IGameLogic gameLogic, IDetectionLogic detections)
        {
            _gameLogic = gameLogic;
            _detections = detections;
        }

        /// <summary>Legt ein lokales Spiel an (Benutzer per Benutzername, Gäste, Bots).</summary>
        [HttpPost]
        [ProducesResponseType<GameStateDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public Task<IActionResult> Create(CreateGameRequest request, CancellationToken ct)
            => WithActor(async actor => StatusCode(StatusCodes.Status201Created, await _gameLogic.CreateGameAsync(actor, request, ct)));

        /// <summary>Eigene Spiele (angelegt oder teilgenommen), neueste zuerst.</summary>
        [HttpGet]
        [ProducesResponseType<PagedResult<GameSummaryDto>>(StatusCodes.Status200OK)]
        public Task<IActionResult> List([FromQuery] GameListQuery query, CancellationToken ct)
            => WithUser(async userId => Ok(await _gameLogic.GetGamesAsync(userId, query, ct)));

        /// <summary>Aktueller Spielstand.</summary>
        [HttpGet("{gameId:long}")]
        [ProducesResponseType<GameStateDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> State(long gameId, CancellationToken ct)
            => WithActor(async actor => Ok(await _gameLogic.GetStateAsync(actor, gameId, ct)));

        /// <summary>Neue Ansagen für den Browser (nach Änderung von AnnouncementCount). Im Kamera-Spiel leer, dort spricht die App.</summary>
        [HttpGet("{gameId:long}")]
        [ProducesResponseType<AnnouncementsDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> Announcements(long gameId, CancellationToken ct, [FromQuery] int after = 0)
            => WithActor(async actor => Ok(await _gameLogic.GetAnnouncementsAsync(actor, gameId, after, ct)));

        /// <summary>Board: zwischen Kamera und Handeingabe wechseln. 409, solange eine Aufnahme der Kamera offen ist.</summary>
        [HttpPost("{gameId:long}")]
        [ProducesResponseType<GameStateDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> InputMode(long gameId, InputModeRequest request, CancellationToken ct)
            => WithActor(async actor => Ok(await _gameLogic.SetInputModeAsync(actor, gameId, request.InputMode!.Value, ct)));

        /// <summary>Erfasst einen Dart. ThrowId vom Client erzeugen und bei Wiederholung beibehalten.</summary>
        [HttpPost("{gameId:long}")]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status409Conflict)]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status422UnprocessableEntity)]
        public Task<IActionResult> Throw(long gameId, ThrowRequest request, CancellationToken ct)
            => WithActor(async actor => ToActionResult(await _gameLogic.ThrowAsync(actor, gameId, request, ct)));

        /// <summary>Nimmt den letzten Dart der laufenden Aufnahme zurück.</summary>
        [HttpPost("{gameId:long}")]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status409Conflict)]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status422UnprocessableEntity)]
        public Task<IActionResult> Undo(long gameId, VersionRequest request, CancellationToken ct)
            => WithActor(async actor => ToActionResult(await _gameLogic.UndoAsync(actor, gameId, request, ct)));

        /// <summary>Stellt den zuletzt zurückgenommenen Dart wieder her.</summary>
        [HttpPost("{gameId:long}")]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status409Conflict)]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status422UnprocessableEntity)]
        public Task<IActionResult> Redo(long gameId, VersionRequest request, CancellationToken ct)
            => WithActor(async actor => ToActionResult(await _gameLogic.RedoAsync(actor, gameId, request, ct)));

        /// <summary>Lässt den Bot am Zug genau einen Dart werfen (für schrittweise Anzeige im Client).</summary>
        [HttpPost("{gameId:long}")]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status409Conflict)]
        [ProducesResponseType<ThrowResponseDto>(StatusCodes.Status422UnprocessableEntity)]
        public Task<IActionResult> BotThrow(long gameId, VersionRequest request, CancellationToken ct)
            => WithActor(async actor =>
            {
                var response = await _gameLogic.BotThrowAsync(actor, gameId, request, ct);
                if (actor.DeviceId is { } deviceId && response is { Status: ThrowStatusEnum.Accepted, State.IsBotTurn: false })
                {
                    await _detections.ResumeAsync(deviceId, ct);
                }

                return ToActionResult(response);
            });

        /// <summary>Online: Spiel aufgeben – der Gegner gewinnt.</summary>
        [HttpPost("{gameId:long}")]
        [ProducesResponseType<GameStateDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Forfeit(long gameId, CancellationToken ct)
            => WithUser(async userId => Ok(await _gameLogic.ForfeitAsync(userId, gameId, ct)));

        /// <summary>Online: Sieg beanspruchen, wenn der Gegner am Zug ist und mindestens 5 Minuten getrennt war.</summary>
        [HttpPost("{gameId:long}")]
        [ProducesResponseType<GameStateDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public Task<IActionResult> ClaimTimeoutWin(long gameId, CancellationToken ct)
            => WithUser(async userId => Ok(await _gameLogic.ClaimTimeoutWinAsync(userId, gameId, ct)));

        private IActionResult ToActionResult(ThrowResponseDto response) => response.Status switch
        {
            ThrowStatusEnum.Accepted or ThrowStatusEnum.Duplicate => Ok(response),
            ThrowStatusEnum.Conflict => Conflict(response),
            _ => UnprocessableEntity(response)
        };

        /// <summary>Benutzer oder Eingabegerät (Board-Modus).</summary>
        private Task<IActionResult> WithActor(Func<GameActor, Task<IActionResult>> action)
            => Execute(() => CurrentActor is { } actor
                ? action(actor)
                : Task.FromResult<IActionResult>(Unauthorized()));

        private Task<IActionResult> WithUser(Func<long, Task<IActionResult>> action)
            => Execute(() => CurrentUserId is { } userId
                ? action(userId)
                : Task.FromResult<IActionResult>(Unauthorized()));
    }
}
