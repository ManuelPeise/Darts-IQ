using Shared.Models.Entities.Online;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IOnlineMatchRepository : IRepository<OnlineMatchEntity>
    {
        /// <summary>Mit Gastgeber, Spielern und Einladungen (inkl. Benutzern).</summary>
        Task<OnlineMatchEntity?> GetWithDetailsAsync(long matchId, CancellationToken ct = default);

        /// <summary>Öffentliche, offene Spiele anderer Gastgeber – neueste zuerst.</summary>
        Task<IReadOnlyList<OnlineMatchEntity>> GetOpenPublicAsync(long excludeUserId, int take, CancellationToken ct = default);

        /// <summary>Offene Spiele, die der Benutzer ausgeschrieben hat.</summary>
        Task<IReadOnlyList<OnlineMatchEntity>> GetOpenHostedByAsync(long userId, CancellationToken ct = default);
    }
}
