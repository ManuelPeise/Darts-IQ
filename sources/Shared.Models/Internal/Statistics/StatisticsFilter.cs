using Shared.Enums;

namespace Shared.Models.Internal.Statistics
{
    /// <summary>Filter für Statistik-Abfragen (Zeitraum bezieht sich auf den Spielbeginn, UTC).</summary>
    public sealed record StatisticsFilter
    {
        public DateTime? From { get; init; }

        /// <summary>Exklusiv.</summary>
        public DateTime? To { get; init; }

        public GameModeEnum? Mode { get; init; }

        public bool ExcludeBotGames { get; init; }
    }
}
