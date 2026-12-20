using Shared.Interfaces.Data.Repositories;

namespace Shared.Interfaces.Data
{
    public interface IUnitOfWork : IAsyncDisposable
    {
        IUserRepository Users { get; }
        IRefreshTokenRepository RefreshTokens { get; }
        IAccountActivationTokenRepository ActivationTokens { get; }
        IPasswordResetTokenRepository PasswordResetTokens { get; }
        IUserProfileRepository Profiles { get; }
        IUserProfilePictureRepository ProfilePictures { get; }
        IGameRepository Games { get; }
        IPlayerLegStatsRepository PlayerLegStats { get; }
        IStatisticsRepository Statistics { get; }
        IOnlineMatchRepository OnlineMatches { get; }
        IGameInvitationRepository GameInvitations { get; }
        IInputDeviceRepository InputDevices { get; }
        IBoardSensorRepository BoardSensors { get; }
        IBoardVisitRepository BoardVisits { get; }
        IBotRepository Bots { get; }

        /// <summary>
        /// Speichert alle Änderungen atomar und setzt die Audit-Felder.
        /// Wirft <c>ConcurrencyConflictException</c> bei parallelem Zugriff (Concurrency-Token oder eindeutiger Index).
        /// </summary>
        Task<int> SaveChangesAsync(CancellationToken ct = default);

        Task BeginTransactionAsync(CancellationToken ct = default);
        Task CommitTransactionAsync(CancellationToken ct = default);
        Task RollbackTransactionAsync(CancellationToken ct = default);
    }
}
