using Shared.Interfaces.Data;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities.Game;
using Shared.Models.Entities.User;

namespace Tests.Unit.TestHelpers
{
    /// <summary>Unit of Work mit gemockten Repositories (NSubstitute).</summary>
    public sealed class FakeUnitOfWork
    {
        public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();
        public IUserRepository Users { get; } = Substitute.For<IUserRepository>();
        public IRefreshTokenRepository RefreshTokens { get; } = Substitute.For<IRefreshTokenRepository>();
        public IAccountActivationTokenRepository ActivationTokens { get; } = Substitute.For<IAccountActivationTokenRepository>();
        public IPasswordResetTokenRepository PasswordResetTokens { get; } = Substitute.For<IPasswordResetTokenRepository>();
        public IUserProfileRepository Profiles { get; } = Substitute.For<IUserProfileRepository>();
        public IUserProfilePictureRepository ProfilePictures { get; } = Substitute.For<IUserProfilePictureRepository>();
        public IGameRepository Games { get; } = Substitute.For<IGameRepository>();
        public IPlayerLegStatsRepository PlayerLegStats { get; } = Substitute.For<IPlayerLegStatsRepository>();
        public IStatisticsRepository Statistics { get; } = Substitute.For<IStatisticsRepository>();
        public IOnlineMatchRepository OnlineMatches { get; } = Substitute.For<IOnlineMatchRepository>();
        public IGameInvitationRepository GameInvitations { get; } = Substitute.For<IGameInvitationRepository>();
        public IInputDeviceRepository InputDevices { get; } = Substitute.For<IInputDeviceRepository>();
        public IBoardSensorRepository BoardSensors { get; } = Substitute.For<IBoardSensorRepository>();
        public FakeBoardVisitRepository BoardVisits { get; } = new();
        public IBotRepository Bots { get; } = Substitute.For<IBotRepository>();

        public FakeUnitOfWork()
        {
            UnitOfWork.Users.Returns(Users);
            UnitOfWork.RefreshTokens.Returns(RefreshTokens);
            UnitOfWork.ActivationTokens.Returns(ActivationTokens);
            UnitOfWork.PasswordResetTokens.Returns(PasswordResetTokens);
            UnitOfWork.Profiles.Returns(Profiles);
            UnitOfWork.ProfilePictures.Returns(ProfilePictures);
            UnitOfWork.Games.Returns(Games);
            UnitOfWork.PlayerLegStats.Returns(PlayerLegStats);
            UnitOfWork.Statistics.Returns(Statistics);
            UnitOfWork.OnlineMatches.Returns(OnlineMatches);
            UnitOfWork.GameInvitations.Returns(GameInvitations);
            UnitOfWork.InputDevices.Returns(InputDevices);
            UnitOfWork.BoardSensors.Returns(BoardSensors);
            UnitOfWork.BoardVisits.Returns(BoardVisits);
            UnitOfWork.Bots.Returns(Bots);
            BoardSensors.GetWithDeviceAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
                .Returns((Shared.Models.Entities.Device.BoardSensorEntity?)null);
            BoardSensors.GetByDeviceAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
                .Returns((Shared.Models.Entities.Device.BoardSensorEntity?)null);
            BoardSensors.GetByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((Shared.Models.Entities.Device.BoardSensorEntity?)null);
            BoardSensors.GetPairingCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((Shared.Models.Entities.Device.SensorPairingCodeEntity?)null);
            InputDevices.GetActiveSessionsAsync(Arg.Any<long>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns(Array.Empty<Shared.Models.Entities.Device.InputDeviceSessionEntity>());
            UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
            Games.GetAnnouncementsAsync(Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
                .Returns(Array.Empty<GameAnnouncementEntity>());

            RefreshTokens.GetActiveByUserIdAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
                .Returns(Array.Empty<RefreshTokenEntity>());
            ActivationTokens.GetOpenByUserIdAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
                .Returns(Array.Empty<AccountActivationTokenEntity>());
            PasswordResetTokens.GetOpenByUserIdAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
                .Returns(Array.Empty<PasswordResetTokenEntity>());
            PlayerLegStats.GetByGameAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
                .Returns(Array.Empty<PlayerLegStatsEntity>());
        }
    }
}
