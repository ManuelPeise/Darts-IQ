using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.External.Game
{
    public class GameSummaryDto
    {
        public long GameId { get; set; }
        public GameModeEnum Mode { get; set; }

        public GameKindEnum Kind { get; set; }
        public GameStatusEnum Status { get; set; }
        public IReadOnlyList<string> Participants { get; set; } = [];
        public string? WinnerName { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? FinishedAt { get; set; }
    }

    public class GameListQuery
    {
        [Range(1, int.MaxValue)]
        public int Page { get; set; } = 1;

        [Range(1, 100)]
        public int PageSize { get; set; } = 20;

        /// <summary>Nur Spiele eines Bereichs (Lokal, Online, Training); leer = alle.</summary>
        public GameKindEnum? Kind { get; set; }
    }
}
