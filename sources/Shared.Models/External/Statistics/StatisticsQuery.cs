using Shared.Enums;

namespace Shared.Models.External.Statistics
{
    public class StatisticsQuery
    {
        /// <summary>Spiele ab diesem Zeitpunkt (UTC, inklusiv).</summary>
        public DateTime? From { get; set; }

        /// <summary>Spiele bis zu diesem Zeitpunkt (UTC, exklusiv).</summary>
        public DateTime? To { get; set; }

        /// <summary>Nur für die Heatmap: auf einen Spielmodus einschränken.</summary>
        public GameModeEnum? Mode { get; set; }

        /// <summary>Nur Spiele eines Bereichs (Lokal, Online, Training); leer = alle.</summary>
        public GameKindEnum? Kind { get; set; }

        /// <summary>Spiele mit Bot-Teilnehmern ausblenden.</summary>
        public bool ExcludeBotGames { get; set; }
    }

    public class TrendQuery : StatisticsQuery
    {
        public StatisticsPeriodEnum Period { get; set; } = StatisticsPeriodEnum.Week;
    }
}
