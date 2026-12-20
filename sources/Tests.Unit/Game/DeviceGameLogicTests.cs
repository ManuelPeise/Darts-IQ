using Logic.Bots;
using Shared.Interfaces.Logic.Bots;
using Logic.Game;
using Logic.Game.Engine;
using Logic.Game.Settings;
using Logic.Game.Stats;
using Shared.Enums;
using Shared.Models.Entities.Bot;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Device;
using Shared.Models.Entities.Game;
using Shared.Models.External.Game;
using Shared.Models.Internal.Game;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Game
{
    /// <summary>Spiele am Eingabegerät: das Gerät gibt für verbundene Spieler, eigene Gäste und Bots ein.</summary>
    public class DeviceGameLogicTests
    {
        private const long DeviceId = 30;
        private const long PlayerId = 2;
        private const long OtherUserId = 3;
        private const long GameId = 300;
        private const long PlayerParticipant = 40;
        private const long GuestParticipant = 41;
        private static readonly DateTimeOffset Start = new(2026, 12, 11, 20, 0, 0, TimeSpan.Zero);

        private readonly FakeUnitOfWork _uow = new();
        private readonly GameLogic _sut;
        private readonly GameActor _device = GameActor.Device(DeviceId);
        private readonly List<InputDeviceSessionEntity> _sessions = [];

        public DeviceGameLogicTests()
        {
            _sut = new GameLogic(_uow.UnitOfWork, new ThrowEngine(), Substitute.For<IBotPlayer>(), Substitute.For<IBotBrain>(), new SystemBotCatalog(), Substitute.For<IBotLearning>(), new X01StatsCalculator(),
                Substitute.For<IGameNotifier>(), Substitute.For<IPresenceTracker>(), new FixedTimeProvider(Start));
            _uow.InputDevices.GetActiveSessionsAsync(DeviceId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(_ => _sessions.ToList());
        }

        private void GivenSession(long userId) => _sessions.Add(new InputDeviceSessionEntity
        {
            DeviceId = DeviceId, UserId = userId, StartedAt = Start.UtcDateTime.AddMinutes(-10), LastActivityAt = Start.UtcDateTime.AddMinutes(-10)
        });

        private GameEntity GivenDeviceGame()
        {
            var game = new GameEntity
            {
                Id = GameId,
                Mode = GameModeEnum.X01,
                SettingsJson = GameSettingsSerializer.Serialize(new X01Settings { StartScore = 301, OutMode = X01OutModeEnum.Straight, LegsToWin = 3 }),
                CreatedByDeviceId = DeviceId
            };
            game.Participants.Add(new GameParticipantEntity { Id = PlayerParticipant, Order = 0, Type = ParticipantTypeEnum.User, UserId = PlayerId, User = TestUsers.Create(id: PlayerId) });
            game.Participants.Add(new GameParticipantEntity { Id = GuestParticipant, Order = 1, Type = ParticipantTypeEnum.Guest, GuestName = "Tom" });
            _uow.Games.GetWithDetailsAsync(GameId, Arg.Any<CancellationToken>()).Returns(game);
            return game;
        }

        private Task<ThrowResponseDto> Throw(GameActor actor, GameEntity game, long participantId)
            => _sut.ThrowAsync(actor, GameId, new ThrowRequest
            {
                ThrowId = Guid.NewGuid(), ParticipantId = participantId, ExpectedVersion = game.Version, Segment = 20, Multiplier = 1
            });

        [Fact]
        public async Task Create_ByDevice_AllowsOnlyConnectedPlayers()
        {
            GivenSession(PlayerId);
            var player = TestUsers.Create(id: PlayerId); player.Username = "anna";
            var stranger = TestUsers.Create(id: OtherUserId); stranger.Username = "ben";
            _uow.Users.GetByUsernameAsync("anna", Arg.Any<CancellationToken>()).Returns(player);
            _uow.Users.GetByUsernameAsync("ben", Arg.Any<CancellationToken>()).Returns(stranger);
            GameEntity? added = null;
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                added = g;
                g.Id = GameId;
                foreach (var p in g.Participants) p.Id = 40 + p.Order;
            }), Arg.Any<CancellationToken>());

            Task<GameStateDto> Create(string username) => _sut.CreateGameAsync(_device, new CreateGameRequest
            {
                Mode = GameModeEnum.X01,
                X01 = new X01SettingsDto { StartScore = 501, OutMode = X01OutModeEnum.Double, LegsToWin = 3 },
                Participants = [new CreateParticipantRequest { Type = ParticipantTypeEnum.User, Username = username }, new CreateParticipantRequest { Type = ParticipantTypeEnum.Guest, GuestName = "Tom" }]
            });

            var ex = await Assert.ThrowsAsync<GameException>(() => Create("ben"));
            var dto = await Create("anna");

            Assert.Equal(GameErrorTypeEnum.InvalidSetup, ex.ErrorType);
            Assert.Equal(DeviceId, added!.CreatedByDeviceId);
            Assert.Null(added.CreatedByUserId);
            Assert.Equal(DeviceId, dto.CreatedByDeviceId);
        }

        /// <summary>Zwei Spieler mit Konto an einem Gerät: ganzes Match, beide bekommen ihre Statistik.</summary>
        [Theory]
        [InlineData(301)]
        [InlineData(501)]
        [InlineData(701)]
        public async Task TwoConnectedMembers_PlayWholeMatchOnOneDevice(int startScore)
        {
            GivenSession(PlayerId);
            GivenSession(OtherUserId);
            var anna = TestUsers.Create(id: PlayerId); anna.Username = "anna";
            var ben = TestUsers.Create(id: OtherUserId); ben.Username = "ben";
            _uow.Users.GetByUsernameAsync("anna", Arg.Any<CancellationToken>()).Returns(anna);
            _uow.Users.GetByUsernameAsync("ben", Arg.Any<CancellationToken>()).Returns(ben);
            GameEntity? game = null;
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                game = g;
                g.Id = GameId;
                foreach (var p in g.Participants) p.Id = 40 + p.Order;
            }), Arg.Any<CancellationToken>());
            _uow.Games.GetWithDetailsAsync(GameId, Arg.Any<CancellationToken>()).Returns(_ => game);
            var stats = new List<PlayerLegStatsEntity>();
            await _uow.PlayerLegStats.AddAsync(Arg.Do<PlayerLegStatsEntity>(stats.Add), Arg.Any<CancellationToken>());
            _uow.PlayerLegStats.GetByGameAsync(GameId, Arg.Any<CancellationToken>()).Returns(_ => stats.ToList());

            var state = await _sut.CreateGameAsync(_device, new CreateGameRequest
            {
                Mode = GameModeEnum.X01,
                X01 = new X01SettingsDto { StartScore = startScore, OutMode = X01OutModeEnum.Double, LegsToWin = 3 },
                Participants =
                [
                    new CreateParticipantRequest { Type = ParticipantTypeEnum.User, Username = "anna" },
                    new CreateParticipantRequest { Type = ParticipantTypeEnum.User, Username = "ben" }
                ]
            });

            for (var i = 0; i < 500 && state.Status == GameStatusEnum.InProgress; i++)
            {
                var current = state.CurrentParticipantId!.Value;
                var dart = NextDart(state.Participants.Single(p => p.Id == current).Remaining!.Value);
                var response = await _sut.ThrowAsync(_device, GameId, new ThrowRequest
                {
                    ThrowId = Guid.NewGuid(), ParticipantId = current, ExpectedVersion = state.Version, Segment = dart.Segment, Multiplier = dart.Multiplier
                });
                Assert.Equal(ThrowStatusEnum.Accepted, response.Status);
                state = response.State;
            }

            // Gleich gute Spieler gewinnen jeweils ihr Leg mit Anwurf: 3:2 für den, der begonnen hat.
            Assert.Equal(GameStatusEnum.Finished, state.Status);
            Assert.Equal((long?)40, game!.WinnerParticipantId);
            Assert.Equal(new[] { 3, 2 }, state.Participants.Select(p => p.LegsWon));
            Assert.Equal((5, 5), (stats.Count(s => s.UserId == PlayerId), stats.Count(s => s.UserId == OtherUserId)));
            Assert.Equal((3, 2), (stats.Count(s => s.UserId == PlayerId && s.Won), stats.Count(s => s.UserId == OtherUserId && s.Won)));
        }

        /// <summary>Einfacher Weg auf null mit Double Out.</summary>
        private static Dart NextDart(int remaining) => remaining switch
        {
            > 62 => Dart.T(20),
            > 60 => Dart.S(20),
            > 40 => Dart.S(remaining - 40),
            _ when remaining % 2 == 0 => Dart.D(remaining / 2),
            _ => Dart.S(1)
        };

        [Fact]
        public async Task Create_ByDevice_AllowsOwnBotsOfConnectedPlayersOnly()
        {
            BotEntity OwnBot(long id, long owner) => new() { Id = id, OwnerUserId = owner, Name = "Mini-Me", BaseBotKey = "rookie", ProfileJson = "{}" };
            var connected = OwnBot(42, PlayerId);
            var foreign = OwnBot(43, OtherUserId);
            _uow.Bots.GetByIdAsync(42, Arg.Any<CancellationToken>()).Returns(connected);
            _uow.Bots.GetByIdAsync(43, Arg.Any<CancellationToken>()).Returns(foreign);
            GivenSession(PlayerId);
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                g.Id = GameId;
                foreach (var p in g.Participants) p.Id = 40 + p.Order;
            }), Arg.Any<CancellationToken>());

            Task<GameStateDto> Create(long botId) => _sut.CreateGameAsync(_device, new CreateGameRequest
            {
                Mode = GameModeEnum.X01,
                X01 = new X01SettingsDto { StartScore = 501, OutMode = X01OutModeEnum.Double, LegsToWin = 3 },
                Participants = [new CreateParticipantRequest { Type = ParticipantTypeEnum.Guest, GuestName = "Tom" }, new CreateParticipantRequest { Type = ParticipantTypeEnum.Bot, BotId = botId }]
            });

            var ex = await Assert.ThrowsAsync<GameException>(() => Create(43));
            var dto = await Create(42);

            Assert.Equal(GameErrorTypeEnum.InvalidSetup, ex.ErrorType);
            Assert.Equal("own-42", dto.Participants[1].BotKey);
        }

        [Fact]
        public async Task Throw_DeviceForConnectedPlayerAndOwnGuest_IsAccepted_AndKeepsSessionAlive()
        {
            GivenSession(PlayerId);
            var game = GivenDeviceGame();

            await Throw(_device, game, PlayerParticipant);
            await Throw(_device, game, PlayerParticipant);
            await Throw(_device, game, PlayerParticipant);
            var guest = await Throw(_device, game, GuestParticipant);

            Assert.Equal(ThrowStatusEnum.Accepted, guest.Status);
            Assert.Equal(Start.UtcDateTime, _sessions.Single().LastActivityAt);
        }

        [Fact]
        public async Task Throw_DeviceForPlayerWithoutSession_ThrowsNotAllowed()
        {
            var game = GivenDeviceGame(); // keine Sitzung (abgemeldet oder abgelaufen)

            var ex = await Assert.ThrowsAsync<GameException>(() => Throw(_device, game, PlayerParticipant));

            Assert.Equal(GameErrorTypeEnum.NotAllowed, ex.ErrorType);
        }

        [Fact]
        public async Task Throw_PlayerOnOwnPhone_StillAllowed_ButNotForDeviceGuest()
        {
            var game = GivenDeviceGame();

            var own = await Throw(GameActor.User(PlayerId), game, PlayerParticipant);

            Assert.Equal(ThrowStatusEnum.Accepted, own.Status);
            await Throw(GameActor.User(PlayerId), game, PlayerParticipant);
            await Throw(GameActor.User(PlayerId), game, PlayerParticipant);
            var ex = await Assert.ThrowsAsync<GameException>(() => Throw(GameActor.User(PlayerId), game, GuestParticipant));
            Assert.Equal(GameErrorTypeEnum.NotAllowed, ex.ErrorType);
        }

        [Fact]
        public async Task OtherDevice_CannotSeeGame()
        {
            GivenDeviceGame();

            var ex = await Assert.ThrowsAsync<GameException>(() => _sut.GetStateAsync(GameActor.Device(99), GameId));

            Assert.Equal(GameErrorTypeEnum.GameNotFound, ex.ErrorType);
        }
    }
}
