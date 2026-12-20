using Shared.Models.Entities.Game;
using Shared.Models.Internal.Statistics;

namespace Shared.Interfaces.Data.Repositories
{
    /// <summary>Lesende Abfragen für Statistiken (ohne Change-Tracking).</summary>
    public interface IStatisticsRepository
    {
        /// <summary>X01-Leg-Statistiken des Benutzers inkl. Spiel (mit Teilnehmern).</summary>
        Task<IReadOnlyList<PlayerLegStatsEntity>> GetX01LegStatsAsync(long userId, StatisticsFilter filter, CancellationToken ct = default);

        /// <summary>Spiele, an denen der Benutzer als registrierter Spieler teilgenommen hat – mit Teilnehmern und Darts.</summary>
        Task<IReadOnlyList<GameEntity>> GetGamesAsync(long userId, StatisticsFilter filter, CancellationToken ct = default);

        /// <summary>Bekannte Lagen aller mit der Kamera gezählten Darts des Benutzers.</summary>
        Task<IReadOnlyList<DartPosition>> GetDartPositionsAsync(long userId, CancellationToken ct = default);
    }
}
