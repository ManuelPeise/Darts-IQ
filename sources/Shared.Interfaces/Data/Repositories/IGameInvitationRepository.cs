using Shared.Models.Entities.Online;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IGameInvitationRepository : IRepository<GameInvitationEntity>
    {
        /// <summary>Mit Absender und Spiel (inkl. Spielern und Einladungen).</summary>
        Task<GameInvitationEntity?> GetWithDetailsAsync(long invitationId, CancellationToken ct = default);

        /// <summary>Offene, nicht abgelaufene Einladungen an den Benutzer – neueste zuerst.</summary>
        Task<IReadOnlyList<GameInvitationEntity>> GetPendingForUserAsync(long userId, DateTime now, CancellationToken ct = default);
    }
}
