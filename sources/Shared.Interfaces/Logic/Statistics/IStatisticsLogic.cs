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

        /// <summary>X01-Übersicht für alle Spiele, nur Training und nur Match. <c>query.Kind</c> wird ignoriert.</summary>
        Task<X01OverviewDto> GetX01OverviewAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);

        /// <summary>X01-Auswertung einzelner Aufnahmen: Verteilung, Darts 1–3, Checkouts nach Rest, Anwurf.</summary>
        Task<X01DetailsDto> GetX01DetailsAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);

        /// <summary>Checkouts mit Double Out: je Doppel mit Fehlwürfen, je Dart der Aufnahme, unter Druck, verschenkte Legs.</summary>
        Task<CheckoutStatsDto> GetCheckoutAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);

        Task<IReadOnlyList<TrendPointDto>> GetX01TrendAsync(long viewerUserId, long userId, TrendQuery query, CancellationToken ct = default);

        Task<IReadOnlyList<DoubleStatDto>> GetDoublesAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);

        Task<HeatmapDto> GetHeatmapAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);

        Task<TrainingStatsDto> GetTrainingAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default);
    }
}
