using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Interfaces.Logic.Bots;
using Shared.Models.External.Bot;

namespace Service.Api.Controllers
{
    /// <summary>Bots: System-Bots, eigene Bots verwalten und Auswahl beim Anlegen eines Spiels.</summary>
    [Authorize]
    public class BotController : ApiControllerBase
    {
        private readonly IBotLogic _bots;

        public BotController(IBotLogic bots)
        {
            _bots = bots;
        }

        /// <summary>System-Bots, sortiert nach Stärke.</summary>
        [HttpGet]
        [ProducesResponseType<IReadOnlyList<BotDto>>(StatusCodes.Status200OK)]
        public IActionResult System() => Ok(_bots.GetSystemBots());

        /// <summary>Auswahl für ein neues Spiel: eigene Bots und System-Bots. Am Eingabegerät die Bots der verbundenen Spieler.</summary>
        [HttpGet]
        [ProducesResponseType<IReadOnlyList<BotDto>>(StatusCodes.Status200OK)]
        public Task<IActionResult> Available(CancellationToken ct)
            => Execute(async () => CurrentActor is { } actor
                ? (IActionResult)Ok(await _bots.GetAvailableAsync(actor, ct))
                : Unauthorized());

        [HttpGet]
        [ProducesResponseType<IReadOnlyList<BotDto>>(StatusCodes.Status200OK)]
        public Task<IActionResult> Mine(CancellationToken ct)
            => WithUser(async userId => Ok(await _bots.GetMineAsync(userId, ct)));

        [HttpPost]
        [ProducesResponseType<BotDto>(StatusCodes.Status201Created)]
        public Task<IActionResult> Create(CreateBotRequest request, CancellationToken ct)
            => WithUser(async userId => StatusCode(StatusCodes.Status201Created, await _bots.CreateAsync(userId, request, ct)));

        [HttpPut("{botId:long}")]
        [ProducesResponseType<BotDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Update(long botId, UpdateBotRequest request, CancellationToken ct)
            => WithUser(async userId => Ok(await _bots.UpdateAsync(userId, botId, request, ct)));

        [HttpDelete("{botId:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public Task<IActionResult> Delete(long botId, CancellationToken ct)
            => WithUser(async userId =>
            {
                await _bots.DeleteAsync(userId, botId, ct);
                return NoContent();
            });

        /// <summary>Eigener Spielstil aus den X01-Spielen (Vorlage „Wie ich“).</summary>
        [HttpGet]
        [ProducesResponseType<StyleAnalysisDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> MyStyle(CancellationToken ct)
            => WithUser(async userId => Ok(await _bots.AnalyseStyleAsync(userId, ct)));

        /// <summary>Fähigkeiten eines eigenen Bots an den eigenen Spielstil angleichen.</summary>
        [HttpPost("{botId:long}")]
        [ProducesResponseType<BotDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> AdoptStyle(long botId, CancellationToken ct)
            => WithUser(async userId => Ok(await _bots.AdoptStyleAsync(userId, botId, ct)));

        /// <summary>Statistik eines eigenen Bots.</summary>
        [HttpGet("{botId:long}")]
        [ProducesResponseType<BotStatsDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Stats(long botId, CancellationToken ct)
            => WithUser(async userId => Ok(await _bots.GetStatsAsync(userId, botId, ct)));

        /// <summary>Entwicklungsgeschichte eines eigenen Bots.</summary>
        [HttpGet("{botId:long}")]
        [ProducesResponseType<IReadOnlyList<BotHistoryDto>>(StatusCodes.Status200OK)]
        public Task<IActionResult> History(long botId, CancellationToken ct)
            => WithUser(async userId => Ok(await _bots.GetHistoryAsync(userId, botId, ct)));

        private Task<IActionResult> WithUser(Func<long, Task<IActionResult>> action)
            => Execute(() => CurrentUserId is { } userId
                ? action(userId)
                : Task.FromResult<IActionResult>(Unauthorized()));
    }
}
