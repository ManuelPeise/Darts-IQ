using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Interfaces.Logic.Bots;
using Shared.Models.External.Bot;

namespace Service.Api.Controllers
{
    /// <summary>Bots: Auswahl beim Anlegen eines Spiels (Mitglieder und Eingabegeräte).</summary>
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
    }
}
