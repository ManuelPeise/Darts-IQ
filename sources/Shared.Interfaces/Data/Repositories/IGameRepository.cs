using Shared.Enums;
using Shared.Models.Entities.Game;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IGameRepository : IRepository<GameEntity>
    {
        /// <summary>Aktuelle Version direkt aus der Datenbank, ohne das Spiel zu laden; null, wenn es das Spiel nicht gibt.</summary>
        Task<long?> GetVersionAsync(long gameId, CancellationToken ct = default);

        /// <summary>Ansagen mit höherer Sequence als <paramref name="after"/>, der Reihe nach (ohne Änderungsverfolgung).</summary>
        Task<IReadOnlyList<GameAnnouncementEntity>> GetAnnouncementsAsync(long gameId, int after, CancellationToken ct = default);

        /// <summary>Lädt ein Spiel mit Teilnehmern (inkl. Benutzer) und allen Darts.</summary>
        Task<GameEntity?> GetWithDetailsAsync(long gameId, CancellationToken ct = default);

        /// <summary>Beendete X01-Spiele, in denen ein eigener Bot mitgespielt hat, inkl. Teilnehmer und Darts (Bot-Statistik).</summary>
        Task<IReadOnlyList<GameEntity>> GetFinishedX01ForBotAsync(long botId, int take, CancellationToken ct = default);

        /// <summary>Beendete X01-Spiele eines Spielers inkl. Teilnehmer und Darts, neueste zuerst (Spielstil-Analyse).</summary>
        Task<IReadOnlyList<GameEntity>> GetFinishedX01WithDartsAsync(long userId, int take, CancellationToken ct = default);

        /// <summary>Spiele, die der Benutzer angelegt hat oder an denen er teilnimmt – neueste zuerst.</summary>
        /// <summary>Spiele, die der Benutzer angelegt hat oder an denen er teilnimmt; optional nur ein Bereich.</summary>
        /// <summary>Laufende Spiele mit mehreren Spielern mit Konto, an denen der Benutzer teilnimmt (inkl. Teilnehmern und Darts).</summary>
        Task<IReadOnlyList<GameEntity>> GetActiveOnlineForUserAsync(long userId, CancellationToken ct = default);

        Task<(IReadOnlyList<GameEntity> Items, int TotalCount)> GetForUserAsync(long userId, GameKindEnum? kind, int skip, int take, CancellationToken ct = default);
    }
}
