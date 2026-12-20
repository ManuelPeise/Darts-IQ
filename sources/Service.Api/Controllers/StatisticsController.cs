using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Interfaces.Logic.Statistics;
using Shared.Models.External.Statistics;

namespace Service.Api.Controllers
{
    /// <summary>
    /// Spielstatistiken. "me" = eigener Benutzer; fremde Statistiken nur bei sichtbarem Profil und
    /// freigegebenem Feld "Statistics" (sonst 404).
    /// </summary>
    [Authorize]
    public class StatisticsController : ApiControllerBase
    {
        private readonly IStatisticsLogic _statistics;

        public StatisticsController(IStatisticsLogic statistics)
        {
            _statistics = statistics;
        }

        /// <summary>X01-Übersicht: Averages, Checkout-Quote, Highscores, Legs und Matches.</summary>
        [HttpGet("me")]
        [HttpGet("{userId:long}")]
        [ProducesResponseType<X01SummaryDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> X01(long? userId, [FromQuery] StatisticsQuery query, CancellationToken ct)
            => ForUser(userId, async (viewer, target) => Ok(await _statistics.GetX01SummaryAsync(viewer, target, query, ct)));

        /// <summary>X01-Übersicht für Gesamt, Training und Match nebeneinander (der Filter "kind" entfällt).</summary>
        [HttpGet("me")]
        [HttpGet("{userId:long}")]
        [ProducesResponseType<X01OverviewDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> X01Overview(long? userId, [FromQuery] StatisticsQuery query, CancellationToken ct)
            => ForUser(userId, async (viewer, target) => Ok(await _statistics.GetX01OverviewAsync(viewer, target, query, ct)));

        /// <summary>X01-Aufnahmen: Punkteverteilung, Darts 1–3, Checkouts nach Rest, Legs mit und ohne Anwurf.</summary>
        [HttpGet("me")]
        [HttpGet("{userId:long}")]
        [ProducesResponseType<X01DetailsDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> X01Details(long? userId, [FromQuery] StatisticsQuery query, CancellationToken ct)
            => ForUser(userId, async (viewer, target) => Ok(await _statistics.GetX01DetailsAsync(viewer, target, query, ct)));

        /// <summary>Checkouts (Double Out): Doppel mit Fehlwürfen, Dart 1–3, unter Druck, verschenkte Legs.</summary>
        [HttpGet("me")]
        [HttpGet("{userId:long}")]
        [ProducesResponseType<CheckoutStatsDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> Checkout(long? userId, [FromQuery] StatisticsQuery query, CancellationToken ct)
            => ForUser(userId, async (viewer, target) => Ok(await _statistics.GetCheckoutAsync(viewer, target, query, ct)));

        /// <summary>X01-Verlauf je Tag, Woche oder Monat.</summary>
        [HttpGet("me")]
        [HttpGet("{userId:long}")]
        [ProducesResponseType<IReadOnlyList<TrendPointDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> X01Trend(long? userId, [FromQuery] TrendQuery query, CancellationToken ct)
            => ForUser(userId, async (viewer, target) => Ok(await _statistics.GetX01TrendAsync(viewer, target, query, ct)));

        /// <summary>Checkout-Quote je Double (X01 Double-Out).</summary>
        [HttpGet("me")]
        [HttpGet("{userId:long}")]
        [ProducesResponseType<IReadOnlyList<DoubleStatDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> Doubles(long? userId, [FromQuery] StatisticsQuery query, CancellationToken ct)
            => ForUser(userId, async (viewer, target) => Ok(await _statistics.GetDoublesAsync(viewer, target, query, ct)));

        /// <summary>Treffer je Feld über alle Darts (optional je Spielmodus).</summary>
        [HttpGet("me")]
        [HttpGet("{userId:long}")]
        [ProducesResponseType<HeatmapDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> Heatmap(long? userId, [FromQuery] StatisticsQuery query, CancellationToken ct)
            => ForUser(userId, async (viewer, target) => Ok(await _statistics.GetHeatmapAsync(viewer, target, query, ct)));

        /// <summary>Bob's 27, Around the Clock, Segment-Training und Cricket.</summary>
        [HttpGet("me")]
        [HttpGet("{userId:long}")]
        [ProducesResponseType<TrainingStatsDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public Task<IActionResult> Training(long? userId, [FromQuery] StatisticsQuery query, CancellationToken ct)
            => ForUser(userId, async (viewer, target) => Ok(await _statistics.GetTrainingAsync(viewer, target, query, ct)));

        private Task<IActionResult> ForUser(long? userId, Func<long, long, Task<IActionResult>> action)
            => Execute(() => CurrentUserId is { } viewer
                ? action(viewer, userId ?? viewer)
                : Task.FromResult<IActionResult>(Unauthorized()));
    }
}
