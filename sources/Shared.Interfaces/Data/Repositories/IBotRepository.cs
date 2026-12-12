using Shared.Models.Entities.Bot;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IBotRepository : IRepository<BotEntity>
    {
        /// <summary>Eigene Bots eines Spielers, nach Namen sortiert.</summary>
        Task<IReadOnlyList<BotEntity>> GetOwnedAsync(long ownerUserId, CancellationToken ct = default);

        Task<int> CountOwnedAsync(long ownerUserId, CancellationToken ct = default);
    }
}
