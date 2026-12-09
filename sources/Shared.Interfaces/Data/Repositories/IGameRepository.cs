using Shared.Enums;
using Shared.Models.Entities.Game;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IGameRepository : IRepository<GameEntity>
    {
        /// <summary>Lädt ein Spiel mit Teilnehmern (inkl. Benutzer) und allen Darts.</summary>
        Task<GameEntity?> GetWithDetailsAsync(long gameId, CancellationToken ct = default);

        /// <summary>Spiele, die der Benutzer angelegt hat oder an denen er teilnimmt – neueste zuerst.</summary>
        /// <summary>Spiele, die der Benutzer angelegt hat oder an denen er teilnimmt; optional nur ein Bereich.</summary>
        /// <summary>Laufende Online-Spiele mit dem Benutzer als Teilnehmer (inkl. Teilnehmern und Darts).</summary>
        Task<IReadOnlyList<GameEntity>> GetActiveOnlineForUserAsync(long userId, CancellationToken ct = default);

        Task<(IReadOnlyList<GameEntity> Items, int TotalCount)> GetForUserAsync(long userId, GameKindEnum? kind, int skip, int take, CancellationToken ct = default);
    }
}
