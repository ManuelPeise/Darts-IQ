using Shared.Models.External.Statistics;

namespace Shared.Interfaces.Logic.Statistics
{
    /// <summary>
    /// Spielstatistiken eines Benutzers. Fremde Statistiken nur, wenn das Profil sichtbar ist und
    /// "Statistics" freigegeben wurde – sonst <c>ProfileException(ProfileNotFound)</c>.
    /// </summary>
    public interface IStatisticsLogic
    {
        Task<X01SummaryDto> GetX01SummaryAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);

        Task<IReadOnlyList<TrendPointDto>> GetX01TrendAsync(long viewerUserId, long userId, TrendQuery query, CancellationToken ct = default);

        Task<IReadOnlyList<DoubleStatDto>> GetDoublesAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);

        Task<HeatmapDto> GetHeatmapAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);

        Task<TrainingStatsDto> GetTrainingAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);
    }
}
