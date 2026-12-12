using Shared.Models.Entities.Bot;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IBotRepository : IRepository<BotEntity>
    {
        /// <summary>Eigene Bots eines Spielers, nach Namen sortiert.</summary>
        Task<IReadOnlyList<BotEntity>> GetOwnedAsync(long ownerUserId, CancellationToken ct = default);

        Task<int> CountOwnedAsync(long ownerUserId, CancellationToken ct = default);

        Task AddHistoryAsync(BotHistoryEntity entry, CancellationToken ct = default);

        /// <summary>Hat der Bot aus diesem Spiel schon gelernt? (Spiel kann nach Undo erneut enden.)</summary>
        Task<bool> HasLearnedFromAsync(long botId, long gameId, CancellationToken ct = default);

        /// <summary>Neueste Einträge zuerst.</summary>
        Task<IReadOnlyList<BotHistoryEntity>> GetHistoryAsync(long botId, int take, CancellationToken ct = default);
    }
}
