using Logic.Devices;
using Logic.Shared.Security;
using Shared.Enums;
using Shared.Interfaces.Logic.Auth;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Device;
using Shared.Models.External.Device;
using Shared.Models.Internal.Auth;
using Shared.Models.Internal.Device;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Devices
{
    public class DeviceLogicTests
    {
        private const long OwnerId = 1;
        private const long PlayerId = 2;
        private const long DeviceId = 30;
        private static readonly DateTimeOffset Start = new(2026, 12, 11, 18, 0, 0, TimeSpan.Zero);

        private readonly FakeUnitOfWork _uow = new();
        private readonly ITokenService _tokens = Substitute.For<ITokenService>();
        private readonly IGameNotifier _notifier = Substitute.For<IGameNotifier>();
        private readonly FixedTimeProvider _time = new(Start);
        private readonly DeviceLogic _sut;

        public DeviceLogicTests()
        {
            _sut = new DeviceLogic(_uow.UnitOfWork, _tokens, _notifier, _time,
                Microsoft.Extensions.Options.Options.Create(new DeviceSettings { PairingUrl = "https://board.test/pair?code={code}" }));
            _uow.InputDevices.GetOwnedAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<InputDeviceEntity>());
            _uow.Users.GetByIdAsync(PlayerId, Arg.Any<CancellationToken>()).Returns(TestUsers.Create(id: PlayerId));
        }

        [Fact]
        public async Task CreatePairingCode_BuildsPairUrlFromSettings()
        {
            GivenDevice();

            var result = await _sut.CreatePairingCodeAsync(DeviceId);

            Assert.Equal($"https://board.test/pair?code={Uri.EscapeDataString(result.Code)}", result.PairUrl);
            Assert.Equal(Start.UtcDateTime + DeviceRules.PairingCodeLifetime, result.ExpiresAt);
        }

        [Fact]
        public async Task CreatePairingCode_WithoutPairingUrl_LeavesPairUrlEmpty()
        {
            GivenDevice();
            var sut = new DeviceLogic(_uow.UnitOfWork, _tokens, _notifier, _time,
                Microsoft.Extensions.Options.Options.Create(new DeviceSettings()));

            var result = await sut.CreatePairingCodeAsync(DeviceId);

            Assert.Null(result.PairUrl);
        }

        private InputDeviceEntity GivenDevice(bool blocked = false)
        {
            var device = new InputDeviceEntity { Id = DeviceId, Name = "Board Vereinsheim", OwnerUserId = OwnerId, TokenHash = SecureToken.Hash("secret"), IsBlocked = blocked };
            _uow.InputDevices.GetByIdAsync(DeviceId, Arg.Any<CancellationToken>()).Returns(device);
            _uow.InputDevices.GetWithSessionsAsync(DeviceId, Arg.Any<CancellationToken>()).Returns(device);
            _uow.InputDevices.GetByTokenHashAsync(SecureToken.Hash("secret"), Arg.Any<CancellationToken>()).Returns(device);
            return device;
        }

        private DevicePairingCodeEntity GivenCode(InputDeviceEntity device, string code, TimeSpan expiresIn, DateTime? usedAt = null)
        {
            var entity = new DevicePairingCodeEntity { DeviceId = device.Id, Device = device, CodeHash = SecureToken.Hash(code), ExpiresAt = Start.UtcDateTime + expiresIn, UsedAt = usedAt };
            _uow.InputDevices.GetPairingCodeAsync(SecureToken.Hash(code), Arg.Any<CancellationToken>()).Returns(entity);
            return entity;
        }

        [Fact]
        public async Task Register_StoresOnlyTokenHash_AndReturnsPlainTokenOnce()
        {
            InputDeviceEntity? added = null;
            await _uow.InputDevices.AddAsync(Arg.Do<InputDeviceEntity>(d => added = d), Arg.Any<CancellationToken>());

            var result = await _sut.RegisterAsync(OwnerId, new RegisterDeviceRequest { Name = " Board Vereinsheim " });

            Assert.NotNull(added);
            Assert.Equal("Board Vereinsheim", added!.Name);
            Assert.Equal(OwnerId, added.OwnerUserId);
            Assert.Equal(SecureToken.Hash(result.DeviceToken), added.TokenHash);
            Assert.NotEqual(result.DeviceToken, added.TokenHash);
        }

        [Fact]
        public async Task Authenticate_BlockedOrUnknown_ThrowsInvalidToken()
        {
            GivenDevice(blocked: true);

            var blocked = await Assert.ThrowsAsync<DeviceException>(() => _sut.AuthenticateAsync("secret"));
            var unknown = await Assert.ThrowsAsync<DeviceException>(() => _sut.AuthenticateAsync("nope"));

            Assert.Equal(DeviceErrorTypeEnum.InvalidDeviceToken, blocked.ErrorType);
            Assert.Equal(DeviceErrorTypeEnum.InvalidDeviceToken, unknown.ErrorType);
        }

        [Fact]
        public async Task Authenticate_ValidToken_ReturnsDeviceAccessToken()
        {
            GivenDevice();
            _tokens.CreateDeviceAccessToken(DeviceId, "Board Vereinsheim").Returns(new AccessTokenResult("jwt", Start.UtcDateTime.AddMinutes(15)));

            var result = await _sut.AuthenticateAsync("secret");

            Assert.Equal("jwt", result.AccessToken);
            Assert.Equal(DeviceId, result.DeviceId);
        }

        [Fact]
        public async Task Pair_ValidCode_CreatesSessionAndNotifiesDevice()
        {
            var device = GivenDevice();
            var code = GivenCode(device, "abc123", TimeSpan.FromSeconds(30));
            InputDeviceSessionEntity? session = null;
            await _uow.InputDevices.AddSessionAsync(Arg.Do<InputDeviceSessionEntity>(s => session = s), Arg.Any<CancellationToken>());

            var dto = await _sut.PairAsync(PlayerId, "abc123");

            Assert.NotNull(session);
            Assert.Equal(PlayerId, session!.UserId);
            Assert.Equal(Start.UtcDateTime, session.LastActivityAt);
            Assert.Equal(Start.UtcDateTime, code.UsedAt);
            Assert.Equal("Board Vereinsheim", dto.DeviceName);
            await _notifier.Received(1).DeviceChangedAsync(DeviceId, Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Pair_ExpiredOrUsedCode_ThrowsInvalidPairingCode()
        {
            var device = GivenDevice();
            GivenCode(device, "old", TimeSpan.FromSeconds(-1));
            GivenCode(device, "used", TimeSpan.FromSeconds(30), usedAt: Start.UtcDateTime.AddSeconds(-5));

            var expired = await Assert.ThrowsAsync<DeviceException>(() => _sut.PairAsync(PlayerId, "old"));
            var used = await Assert.ThrowsAsync<DeviceException>(() => _sut.PairAsync(PlayerId, "used"));

            Assert.Equal(DeviceErrorTypeEnum.InvalidPairingCode, expired.ErrorType);
            Assert.Equal(DeviceErrorTypeEnum.InvalidPairingCode, used.ErrorType);
        }

        [Fact]
        public async Task Pair_AlreadyConnected_RefreshesExistingSession()
        {
            var device = GivenDevice();
            GivenCode(device, "again", TimeSpan.FromSeconds(30));
            var existing = new InputDeviceSessionEntity { DeviceId = DeviceId, UserId = PlayerId, StartedAt = Start.UtcDateTime.AddHours(-1), LastActivityAt = Start.UtcDateTime.AddHours(-1) };
            _uow.InputDevices.GetActiveSessionsAsync(DeviceId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns([existing]);

            await _sut.PairAsync(PlayerId, "again");

            await _uow.InputDevices.DidNotReceive().AddSessionAsync(Arg.Any<InputDeviceSessionEntity>(), Arg.Any<CancellationToken>());
            Assert.Equal(Start.UtcDateTime, existing.LastActivityAt);
        }

        [Fact]
        public async Task Block_ByOwner_EndsAllSessions_ByOtherUser_NotFound()
        {
            var device = GivenDevice();
            device.Sessions.Add(new InputDeviceSessionEntity { UserId = PlayerId, LastActivityAt = Start.UtcDateTime });

            var other = await Assert.ThrowsAsync<DeviceException>(() => _sut.SetBlockedAsync(PlayerId, DeviceId, true));
            var dto = await _sut.SetBlockedAsync(OwnerId, DeviceId, true);

            Assert.Equal(DeviceErrorTypeEnum.DeviceNotFound, other.ErrorType);
            Assert.True(dto.IsBlocked);
            Assert.All(device.Sessions, s => Assert.Equal(Start.UtcDateTime, s.EndedAt));
        }

        [Fact]
        public void Session_IdleLongerThanTimeout_IsInactive()
        {
            var session = new InputDeviceSessionEntity { LastActivityAt = Start.UtcDateTime - DeviceRules.SessionIdleTimeout };
            Assert.False(session.IsActiveAt(Start.UtcDateTime, DeviceRules.SessionIdleTimeout));
            session.LastActivityAt = Start.UtcDateTime.AddMinutes(-5);
            Assert.True(session.IsActiveAt(Start.UtcDateTime, DeviceRules.SessionIdleTimeout));
        }
    }
}
