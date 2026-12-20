using Logic.Devices;
using Logic.Shared.Security;
using Shared.Enums;
using Shared.Interfaces.Logic.Auth;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Device;
using Shared.Models.External.Device;
using Shared.Models.External.Game;
using Shared.Models.Internal;
using Shared.Models.Internal.Auth;
using Shared.Models.Internal.Device;
using Shared.Models.Internal.Game;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Devices
{
    public class SensorLogicTests
    {
        private const long DeviceId = 30;
        private const long SensorId = 70;
        private static readonly DateTimeOffset Start = new(2026, 12, 20, 18, 0, 0, TimeSpan.Zero);

        private readonly FakeUnitOfWork _uow = new();
        private readonly ITokenService _tokens = Substitute.For<ITokenService>();
        private readonly IGameNotifier _notifier = Substitute.For<IGameNotifier>();
        private readonly FixedTimeProvider _time = new(Start);
        private readonly SensorStatusTracker _tracker;
        private readonly IGameLogic _games = Substitute.For<IGameLogic>();
        private readonly AnnouncementSignal _signal = new();
        private readonly InputDeviceEntity _board = new() { Id = DeviceId, Name = "Board Vereinsheim", OwnerUserId = 1, TokenHash = "x" };
        private readonly SensorLogic _sut;

        public SensorLogicTests()
        {
            _tracker = new SensorStatusTracker(_time);
            _sut = new SensorLogic(_uow.UnitOfWork, _tokens, _tracker, _notifier, _games, _signal, _time,
                Microsoft.Extensions.Options.Options.Create(new DeviceSettings { SensorPairingUrl = "https://board.test/sensor?code={code}" }));
            _uow.InputDevices.GetByIdAsync(DeviceId, Arg.Any<CancellationToken>()).Returns(_board);
        }

        private BoardSensorEntity GivenSensor()
        {
            var sensor = new BoardSensorEntity { Id = SensorId, DeviceId = DeviceId, Device = _board, Name = "Galaxy S24", TokenHash = SecureToken.Hash("secret") };
            _uow.BoardSensors.GetWithDeviceAsync(SensorId, Arg.Any<CancellationToken>()).Returns(sensor);
            _uow.BoardSensors.GetByDeviceAsync(DeviceId, Arg.Any<CancellationToken>()).Returns(sensor);
            _uow.BoardSensors.GetByTokenHashAsync(SecureToken.Hash("secret"), Arg.Any<CancellationToken>()).Returns(sensor);
            return sensor;
        }

        private SensorPairingCodeEntity GivenCode(string code, TimeSpan expiresIn, DateTime? usedAt = null)
        {
            var entity = new SensorPairingCodeEntity { DeviceId = DeviceId, Device = _board, CodeHash = SecureToken.Hash(code), ExpiresAt = Start.UtcDateTime + expiresIn, UsedAt = usedAt };
            _uow.BoardSensors.GetPairingCodeAsync(SecureToken.Hash(code), Arg.Any<CancellationToken>()).Returns(entity);
            return entity;
        }

        private static ClaimSensorRequest Claim(string code) => new() { Code = code, Name = " Galaxy S24 " };

        private static SensorHeartbeatRequest Beat(SensorStateEnum state, string? problem = null) => new() { State = state, Problem = problem };

        [Fact]
        public async Task CreatePairingCode_StoresOnlyHash_AndBuildsUrl()
        {
            SensorPairingCodeEntity? added = null;
            await _uow.BoardSensors.AddPairingCodeAsync(Arg.Do<SensorPairingCodeEntity>(c => added = c), Arg.Any<CancellationToken>());

            var result = await _sut.CreatePairingCodeAsync(DeviceId);

            Assert.Equal(SecureToken.Hash(result.Code), added!.CodeHash);
            Assert.Equal(Start.UtcDateTime + SensorRules.PairingCodeLifetime, result.ExpiresAt);
            Assert.Equal($"https://board.test/sensor?code={Uri.EscapeDataString(result.Code)}", result.PairUrl);
        }

        [Fact]
        public async Task Claim_ValidCode_StoresOnlyTokenHash_AndNotifiesBoard()
        {
            var code = GivenCode("abc", TimeSpan.FromMinutes(1));
            BoardSensorEntity? added = null;
            await _uow.BoardSensors.AddAsync(Arg.Do<BoardSensorEntity>(s => added = s), Arg.Any<CancellationToken>());

            var result = await _sut.ClaimAsync(Claim("abc"));

            Assert.Equal(SecureToken.Hash(result.SensorToken), added!.TokenHash);
            Assert.Equal("Galaxy S24", added.Name);
            Assert.Equal(DeviceId, added.DeviceId);
            Assert.Equal("Board Vereinsheim", result.DeviceName);
            Assert.Equal(Start.UtcDateTime, code.UsedAt);
            await _notifier.Received(1).DeviceChangedAsync(DeviceId, Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Claim_UnknownExpiredOrUsedCode_ThrowsInvalidPairingCode()
        {
            GivenCode("old", TimeSpan.Zero);
            GivenCode("used", TimeSpan.FromMinutes(1), usedAt: Start.UtcDateTime.AddSeconds(-5));

            foreach (var code in new[] { "unknown", "old", "used" })
            {
                var ex = await Assert.ThrowsAsync<DeviceException>(() => _sut.ClaimAsync(Claim(code)));
                Assert.Equal(DeviceErrorTypeEnum.InvalidPairingCode, ex.ErrorType);
            }

            await _uow.BoardSensors.DidNotReceive().AddAsync(Arg.Any<BoardSensorEntity>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Claim_PlayerCode_IsNotAccepted()
        {
            _uow.InputDevices.GetPairingCodeAsync(SecureToken.Hash("player"), Arg.Any<CancellationToken>())
                .Returns(new DevicePairingCodeEntity { DeviceId = DeviceId, Device = _board, ExpiresAt = Start.UtcDateTime.AddMinutes(1) });

            var ex = await Assert.ThrowsAsync<DeviceException>(() => _sut.ClaimAsync(Claim("player")));

            Assert.Equal(DeviceErrorTypeEnum.InvalidPairingCode, ex.ErrorType);
        }

        [Fact]
        public async Task Claim_ReplacesPreviousSensor()
        {
            var previous = GivenSensor();
            _tracker.Report(SensorId, SensorStateEnum.Running, null);
            GivenCode("new", TimeSpan.FromMinutes(1));

            await _sut.ClaimAsync(Claim("new"));

            _uow.BoardSensors.Received(1).Remove(previous);
            await _uow.BoardSensors.Received(1).AddAsync(Arg.Any<BoardSensorEntity>(), Arg.Any<CancellationToken>());
            Assert.Null(_tracker.Get(SensorId));
        }

        [Fact]
        public async Task Claim_ParallelClaim_ThrowsInvalidPairingCode()
        {
            GivenCode("abc", TimeSpan.FromMinutes(1));
            _uow.UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
                .Returns(Task.FromException<int>(new ConcurrencyConflictException("parallel", new Exception())));

            var ex = await Assert.ThrowsAsync<DeviceException>(() => _sut.ClaimAsync(Claim("abc")));

            Assert.Equal(DeviceErrorTypeEnum.InvalidPairingCode, ex.ErrorType);
        }

        [Fact]
        public async Task Authenticate_ValidToken_ReturnsSensorAccessToken()
        {
            GivenSensor();
            _tokens.CreateSensorAccessToken(SensorId, "Galaxy S24").Returns(new AccessTokenResult("jwt", Start.UtcDateTime.AddMinutes(15)));

            var result = await _sut.AuthenticateAsync("secret");

            Assert.Equal("jwt", result.AccessToken);
            Assert.Equal("Board Vereinsheim", result.DeviceName);
        }

        [Fact]
        public async Task BlockedBoard_RejectsSensorEverywhere()
        {
            GivenSensor();
            GivenCode("abc", TimeSpan.FromMinutes(1));
            _board.IsBlocked = true;

            var auth = await Assert.ThrowsAsync<DeviceException>(() => _sut.AuthenticateAsync("secret"));
            var beat = await Assert.ThrowsAsync<DeviceException>(() => _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.Running)));
            var claim = await Assert.ThrowsAsync<DeviceException>(() => _sut.ClaimAsync(Claim("abc")));

            Assert.Equal(DeviceErrorTypeEnum.InvalidDeviceToken, auth.ErrorType);
            Assert.Equal(DeviceErrorTypeEnum.InvalidDeviceToken, beat.ErrorType);
            Assert.Equal(DeviceErrorTypeEnum.InvalidPairingCode, claim.ErrorType);
        }

        [Fact]
        public async Task Heartbeat_NotifiesBoardOnlyOnChange()
        {
            GivenSensor();

            await _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.Running));                       // neu
            await _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.Running));                       // unverändert
            await _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.Error, "Kamera ausgefallen"));   // Zustand
            _time.Now += SensorRules.OfflineAfter;
            await _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.Error, "Kamera ausgefallen"));   // wieder verbunden

            await _notifier.Received(3).DeviceChangedAsync(DeviceId, Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Status_ShowsStateWhileOnline_AndOfflineAfterTimeout()
        {
            GivenSensor();
            await _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.Error, "Kamera ausgefallen"));

            var online = await _sut.GetStatusAsync(DeviceId);
            _time.Now += SensorRules.OfflineAfter;
            var offline = await _sut.GetStatusAsync(DeviceId);

            Assert.True(online.IsOnline);
            Assert.Equal(SensorStateEnum.Error, online.State);
            Assert.Equal("Kamera ausgefallen", online.Problem);
            Assert.True(offline.IsPaired);
            Assert.False(offline.IsOnline);
            Assert.Null(offline.State);
            Assert.Equal(Start.UtcDateTime, offline.LastSeenAt);
        }

        [Fact]
        public async Task Heartbeat_ReturnsCorrectionsOnce_WithoutManualDarts()
        {
            GivenSensor();
            _board.ActiveGameId = 5;
            var visit = new BoardVisitEntity { DeviceId = DeviceId };
            _uow.BoardVisits.Visits.Add(visit);
            SensorHeartbeatRequest Ask(DateTime? cursor) => new() { State = SensorStateEnum.Running, WantsCorrections = true, CorrectionsCursor = cursor };

            var first = await _sut.HeartbeatAsync(SensorId, Ask(null));
            var corrected = new DartDetectionEntity { Visit = visit, ThrowId = Guid.NewGuid(), DetectedSegment = 1, DetectedMultiplier = 1, Segment = 20, Multiplier = 3, CorrectedAt = Start.UtcDateTime.AddSeconds(3) };
            visit.Detections.Add(corrected);
            visit.Detections.Add(new DartDetectionEntity { Visit = visit, ThrowId = Guid.NewGuid(), Segment = 5, Multiplier = 1, CorrectedAt = Start.UtcDateTime.AddSeconds(4) });
            var second = await _sut.HeartbeatAsync(SensorId, Ask(first.CorrectionsCursor));
            var third = await _sut.HeartbeatAsync(SensorId, Ask(second.CorrectionsCursor));

            Assert.True(first.IsGameOpen);
            Assert.Empty(first.Corrections);
            var dto = Assert.Single(second.Corrections);
            Assert.Equal(corrected.ThrowId, dto.ThrowId);
            Assert.Equal(20, dto.Segment);
            Assert.Empty(third.Corrections);
        }

        [Fact]
        public async Task EmptyBoard_ReachesSensor_AndExpires()
        {
            GivenSensor();
            var before = await _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.WaitingForEmpty));

            await _sut.ReportEmptyBoardAsync(DeviceId);
            var first = await _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.WaitingForEmpty));
            var repeated = await _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.Running));
            _time.Now += SensorRules.EmptyBoardRequestLifetime;
            var expired = await _sut.HeartbeatAsync(SensorId, Beat(SensorStateEnum.Running));

            Assert.Null(before.EmptyBoardRequest);
            Assert.NotNull(first.EmptyBoardRequest);
            Assert.Equal(first.EmptyBoardRequest, repeated.EmptyBoardRequest);
            Assert.Null(expired.EmptyBoardRequest);
        }

        [Fact]
        public async Task EmptyBoard_WithoutSensor_DoesNothing()
        {
            await _sut.ReportEmptyBoardAsync(DeviceId);

            Assert.Null(_tracker.GetEmptyBoardRequest(SensorId));
        }

        private void GivenTarget(long? gameId)
            => _uow.BoardSensors.GetTargetAsync(SensorId, Arg.Any<CancellationToken>()).Returns(new SensorTarget(DeviceId, gameId));

        private void GivenAnnouncements(long gameId, int after, params string[] texts)
            => _games.GetAnnouncementsAsync(Arg.Any<GameActor>(), gameId, after, GameInputModeEnum.Automatic, Arg.Any<CancellationToken>())
                .Returns(new AnnouncementsDto { GameId = gameId, Cursor = after + texts.Length, Items = texts.Select((t, i) => new AnnouncementDto { Sequence = after + i + 1, Text = t }).ToList() });

        [Fact]
        public async Task Announcements_WaitUntilSignal()
        {
            GivenTarget(5);
            GivenAnnouncements(5, 3);

            var waiting = _sut.WaitForAnnouncementsAsync(SensorId, 5, 3);
            await Task.Delay(50);
            Assert.False(waiting.IsCompleted);

            GivenAnnouncements(5, 3, "Bust!");
            _signal.Pulse(DeviceId);
            var result = await waiting;

            Assert.Equal("Bust!", result.Items.Single().Text);
            Assert.Equal(4, result.Cursor);
        }

        [Fact]
        public async Task Announcements_OtherGameOpened_StartsFromBeginning()
        {
            GivenTarget(6);
            GivenAnnouncements(6, 0, "Game On!");

            var result = await _sut.WaitForAnnouncementsAsync(SensorId, 5, 3);

            Assert.Equal((long?)6, result.GameId);
            Assert.Equal("Game On!", result.Items.Single().Text);
        }

        [Fact]
        public async Task Announcements_RemovedSensor_IsRejected()
        {
            _uow.BoardSensors.GetTargetAsync(SensorId, Arg.Any<CancellationToken>()).Returns((SensorTarget?)null);

            var ex = await Assert.ThrowsAsync<DeviceException>(() => _sut.WaitForAnnouncementsAsync(SensorId, null, 0));

            Assert.Equal(DeviceErrorTypeEnum.InvalidDeviceToken, ex.ErrorType);
        }

        private static GameStateDto X01State(long version) => new()
        {
            GameId = 5, Version = version, Mode = GameModeEnum.X01, InputMode = GameInputModeEnum.Automatic, Status = GameStatusEnum.InProgress,
            X01 = new X01SettingsDto { StartScore = 501, LegsToWin = 3 }, CurrentLegNumber = 2, CurrentParticipantId = 11, Suggestions = ["T20 D20"],
            Participants =
            [
                new ParticipantStateDto { Id = 10, Name = "Max", Type = ParticipantTypeEnum.User, LegsWon = 1, Remaining = 321 },
                new ParticipantStateDto { Id = 11, Name = "Bot", Type = ParticipantTypeEnum.Bot, Remaining = 100 }
            ],
            Legs =
            [
                new LegDto { LegNumber = 1, Turns = [new TurnDto { ParticipantId = 11, IsComplete = true, Points = 60, Darts = [new DartDto { Segment = 20, Multiplier = 3, Label = "T20", Score = 60 }] }] },
                new LegDto { LegNumber = 2 }
            ]
        };

        [Fact]
        public async Task Game_WaitsForNewVersion_AndReturnsCompactState()
        {
            GivenTarget(5);
            _uow.Games.GetVersionAsync(5, Arg.Any<CancellationToken>()).Returns(7L);
            _games.GetStateAsync(Arg.Any<GameActor>(), 5, Arg.Any<CancellationToken>()).Returns(X01State(8));

            var waiting = _sut.WaitForGameAsync(SensorId, 5, 7);
            await Task.Delay(50);
            Assert.False(waiting.IsCompleted);

            _uow.Games.GetVersionAsync(5, Arg.Any<CancellationToken>()).Returns(8L);
            _signal.Pulse(DeviceId);
            var game = (await waiting).Game!;

            Assert.Equal((5L, 8L, "501 · Leg 2 · First to 3"), (game.GameId, game.Version, game.Title));
            Assert.Equal(new[] { "321", "100" }, game.Players.Select(p => p.Value));
            Assert.Equal(new[] { false, true }, game.Players.Select(p => p.IsCurrent));
            Assert.Equal("T20 D20", game.Checkout);
            Assert.Equal(("Bot", true, 60, "T20"), (game.LastTurn!.PlayerName, game.LastTurn.IsBot, game.LastTurn.Points, game.LastTurn.Darts.Single().Label));
        }

        [Fact]
        public async Task Game_OpenedOrClosed_AnswersAtOnce()
        {
            GivenTarget(5);
            _uow.Games.GetVersionAsync(5, Arg.Any<CancellationToken>()).Returns(1L);
            _games.GetStateAsync(Arg.Any<GameActor>(), 5, Arg.Any<CancellationToken>()).Returns(X01State(1));
            var opened = await _sut.WaitForGameAsync(SensorId, null, null);

            GivenTarget(null);
            var closed = await _sut.WaitForGameAsync(SensorId, 5, 1);

            Assert.NotNull(opened.Game);
            Assert.Null(closed.Game);
        }

        [Fact]
        public async Task Game_Deleted_WaitsInsteadOfAnsweringAtOnce()
        {
            GivenTarget(5);
            _uow.Games.GetVersionAsync(5, Arg.Any<CancellationToken>()).Returns((long?)null);

            var waiting = _sut.WaitForGameAsync(SensorId, null, null);
            await Task.Delay(50);

            Assert.False(waiting.IsCompleted);
        }

        [Fact]
        public async Task Status_WithoutSensor_IsNotPaired()
        {
            var status = await _sut.GetStatusAsync(DeviceId);

            Assert.False(status.IsPaired);
            Assert.False(status.IsOnline);
        }

        [Fact]
        public async Task Remove_DeletesSensor_AndNotifiesBoard()
        {
            var sensor = GivenSensor();
            _tracker.Report(SensorId, SensorStateEnum.Running, null);

            await _sut.RemoveAsync(DeviceId);

            _uow.BoardSensors.Received(1).Remove(sensor);
            Assert.Null(_tracker.Get(SensorId));
            await _notifier.Received(1).DeviceChangedAsync(DeviceId, Arg.Any<CancellationToken>());
        }
    }
}
