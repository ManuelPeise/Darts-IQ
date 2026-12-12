using Logic.Bots;
using Shared.Interfaces.Logic.Bots;
using Logic.Game;
using Logic.Game.Engine;
using Logic.Game.Settings;
using Logic.Game.Stats;
using Shared.Enums;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Game;
using Shared.Models.Entities.User;
using Shared.Models.External.Game;
using Shared.Models.Internal;
using Shared.Models.Internal.Game;
using Shared.Models.Internal.Bot;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Game
{
    public class GameLogicTests
    {
        private const long OwnerId = 1;
        private const long GameId = 100;
        private const long UserParticipant = 10;
        private const long GuestParticipant = 11;
        private const long BotParticipant = 12;

        private readonly FakeUnitOfWork _uow = new();
        private readonly IBotPlayer _bot = Substitute.For<IBotPlayer>();
        private readonly IBotBrain _brain = Substitute.For<IBotBrain>();
        private static readonly IGameNotifier Notifier = Substitute.For<IGameNotifier>();
        private static readonly IPresenceTracker Presence = Substitute.For<IPresenceTracker>();
        private static readonly TimeProvider Time = TimeProvider.System;
        private readonly GameLogic _sut;
        private readonly List<PlayerLegStatsEntity> _storedStats = [];

        public GameLogicTests()
        {
            _sut = new GameLogic(_uow.UnitOfWork, new ThrowEngine(), _bot, _brain, new SystemBotCatalog(), Substitute.For<IBotLearning>(), new X01StatsCalculator(), Notifier, Presence, Time);

            _uow.PlayerLegStats.GetByGameAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(_ => _storedStats.ToList());
            _uow.PlayerLegStats.When(r => r.AddAsync(Arg.Any<PlayerLegStatsEntity>(), Arg.Any<CancellationToken>()))
                .Do(ci => _storedStats.Add(ci.Arg<PlayerLegStatsEntity>()));
            _uow.PlayerLegStats.When(r => r.Remove(Arg.Any<PlayerLegStatsEntity>()))
                .Do(ci => _storedStats.Remove(ci.Arg<PlayerLegStatsEntity>()));
        }

        /// <summary>Spiel des Owners: Benutzer (UserId 5), Gast, optional Bot. 301 Straight-Out, First to 3.</summary>
        private GameEntity GivenGame(bool withBot = false, X01OutModeEnum outMode = X01OutModeEnum.Straight)
        {
            var game = new GameEntity
            {
                Id = GameId,
                Mode = GameModeEnum.X01,
                SettingsJson = GameSettingsSerializer.Serialize(new X01Settings { StartScore = 301, OutMode = outMode, LegsToWin = 3 }),
                CreatedByUserId = OwnerId
            };
            game.Participants.Add(new GameParticipantEntity { Id = UserParticipant, Order = 0, Type = ParticipantTypeEnum.User, UserId = OwnerId, User = TestUsers.Create(id: OwnerId) });
            game.Participants.Add(new GameParticipantEntity { Id = GuestParticipant, Order = 1, Type = ParticipantTypeEnum.Guest, GuestName = "Gast" });
            if (withBot)
            {
                game.Participants.Add(new GameParticipantEntity { Id = BotParticipant, Order = 2, Type = ParticipantTypeEnum.Bot, BotLevel = 3 });
            }

            _uow.Games.GetWithDetailsAsync(GameId, Arg.Any<CancellationToken>()).Returns(game);
            return game;
        }

        private async Task<ThrowResponseDto> ThrowAsync(GameEntity game, long participantId, Dart dart, Guid? throwId = null)
            => await _sut.ThrowAsync(OwnerId, GameId, new ThrowRequest
            {
                ThrowId = throwId ?? Guid.NewGuid(),
                ParticipantId = participantId,
                ExpectedVersion = game.Version,
                Segment = dart.Segment,
                Multiplier = dart.Multiplier
            });

        private async Task ThrowsAsync(GameEntity game, long participantId, string darts)
        {
            foreach (var text in darts.Split(' '))
            {
                var response = await ThrowAsync(game, participantId, Dart.Parse(text));
                Assert.Equal(ThrowStatusEnum.Accepted, response.Status);
            }
        }

        // ---------------- Anlage

        private static CreateGameRequest Request(params CreateParticipantRequest[] participants) => new()
        {
            Mode = GameModeEnum.X01,
            X01 = new X01SettingsDto { StartScore = 501, OutMode = X01OutModeEnum.Double, LegsToWin = 3 },
            Participants = participants.ToList()
        };

        private static CreateParticipantRequest User(string name) => new() { Type = ParticipantTypeEnum.User, Username = name };
        private static CreateParticipantRequest Guest(string name) => new() { Type = ParticipantTypeEnum.Guest, GuestName = name };
        private static CreateParticipantRequest Bot(int? level) => new() { Type = ParticipantTypeEnum.Bot, BotLevel = level };

        [Fact]
        public async Task Create_WithUserGuestAndBot_ReturnsInitialState()
        {
            // "max" ist der Ersteller selbst – andere Mitglieder kommen per Einladung dazu.
            _uow.Users.GetByUsernameAsync("max", Arg.Any<CancellationToken>()).Returns(TestUsers.Create(id: OwnerId));
            GameEntity? added = null;
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                // Simuliert die Id-Vergabe der Datenbank beim Speichern.
                added = g;
                g.Id = GameId;
                foreach (var participant in g.Participants)
                {
                    participant.Id = 10 + participant.Order;
                }
            }), Arg.Any<CancellationToken>());

            var dto = await _sut.CreateGameAsync(OwnerId, Request(User("max"), Guest(" Tom "), Bot(3)));

            Assert.NotNull(added);
            Assert.Equal(OwnerId, added!.CreatedByUserId);
            Assert.Equal(3, dto.Participants.Count);
            Assert.Equal(new[] { "testuser", "Tom", "Bot (Stufe 3)" }, dto.Participants.Select(p => p.Name));
            Assert.All(dto.Participants, p => Assert.Equal(501, p.Remaining));
            Assert.Equal(0, dto.Version);
            Assert.Equal(10, dto.CurrentParticipantId);
            Assert.Equal(GameStatusEnum.InProgress, dto.Status);
            Assert.Equal(GameKindEnum.Match, added.Kind);
            Assert.Equal(GameKindEnum.Match, dto.Kind);
        }

        [Theory]
        [InlineData(GameModeEnum.X01, GameKindEnum.Match)]
        [InlineData(GameModeEnum.Cricket, GameKindEnum.Match)]
        [InlineData(GameModeEnum.AroundTheClock, GameKindEnum.Training)]
        [InlineData(GameModeEnum.Bobs27, GameKindEnum.Training)]
        [InlineData(GameModeEnum.SegmentTraining, GameKindEnum.Training)]
        public void KindFor_SeparatesLocalAndTraining(GameModeEnum mode, GameKindEnum expected)
            => Assert.Equal(expected, GameLogic.KindFor(mode));

        [Theory]
        [InlineData(GameKindEnum.Training, GameModeEnum.X01, true)]
        [InlineData(GameKindEnum.Match, GameModeEnum.AroundTheClock, true)]
        [InlineData(GameKindEnum.Match, GameModeEnum.Bobs27, false)]
        [InlineData(GameKindEnum.Match, GameModeEnum.SegmentTraining, false)]
        [InlineData(GameKindEnum.Training, GameModeEnum.Cricket, false)]
        public void IsAllowed_ModesPerArea(GameKindEnum kind, GameModeEnum mode, bool expected)
            => Assert.Equal(expected, GameLogic.IsAllowed(kind, mode));

        [Fact]
        public async Task Create_X01InTraining_UsesRequestedKind()
        {
            GameEntity? added = null;
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                added = g;
                g.Id = GameId;
                foreach (var participant in g.Participants)
                {
                    participant.Id = 10 + participant.Order;
                }
            }), Arg.Any<CancellationToken>());

            var request = Request(Guest("Tom"));
            request.Kind = GameKindEnum.Training;
            var dto = await _sut.CreateGameAsync(OwnerId, request);

            Assert.Equal(GameKindEnum.Training, added!.Kind);
            Assert.Equal(GameKindEnum.Training, dto.Kind);
        }

        [Fact]
        public async Task Create_DisallowedKind_ThrowsInvalidSetup()
        {
            var cricketTraining = Request(Guest("Tom"));
            cricketTraining.Mode = GameModeEnum.Cricket;
            cricketTraining.Cricket = new CricketSettingsDto { LegsToWin = 3 };
            cricketTraining.Kind = GameKindEnum.Training;

            var ex = await Assert.ThrowsAsync<GameException>(() => _sut.CreateGameAsync(OwnerId, cricketTraining));

            Assert.Equal(GameErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }

        [Fact]
        public async Task Create_OtherOrUnknownMember_IsRejectedWithSameMessage()
        {
            _uow.Users.GetByUsernameAsync("anna", Arg.Any<CancellationToken>()).Returns(TestUsers.Create(id: 6));

            var unknown = await Assert.ThrowsAsync<GameException>(() => _sut.CreateGameAsync(OwnerId, Request(User("nobody"))));
            var other = await Assert.ThrowsAsync<GameException>(() => _sut.CreateGameAsync(OwnerId, Request(User("anna"))));

            // Mitglieder kommen per Einladung dazu; gleiche Meldung → keine Benutzernamen ausprobierbar.
            Assert.Equal(GameErrorTypeEnum.InvalidSetup, unknown.ErrorType);
            Assert.Equal(GameErrorTypeEnum.InvalidSetup, other.ErrorType);
            Assert.Equal(unknown.Message, other.Message);
        }

        [Fact]
        public async Task Create_InvalidSetups_ThrowInvalidSetup()
        {
            _uow.Users.GetByUsernameAsync("max", Arg.Any<CancellationToken>()).Returns(TestUsers.Create(id: 5));

            var badStarter = Request(Guest("A"));
            badStarter.StartingParticipantIndex = 1;                  // Startspieler außerhalb
            var badSettings = Request(Guest("A"));
            badSettings.X01!.StartScore = 401;                        // kein gültiger Startwert

            var cases = new List<CreateGameRequest>
            {
                Request(User("max"), User("max")),                     // doppelt
                Request(Guest(" ")),                                   // Gastname fehlt
                Request(Bot(null)),                                    // Bot-Stärke fehlt
                Request(),                                             // keine Teilnehmer
                badStarter,
                badSettings
            };

            foreach (var request in cases)
            {
                var ex = await Assert.ThrowsAsync<GameException>(() => _sut.CreateGameAsync(OwnerId, request));
                Assert.Equal(GameErrorTypeEnum.InvalidSetup, ex.ErrorType);
            }
        }

        // ---------------- Zugriff

        [Fact]
        public async Task GetState_ParticipatingUser_CanRead_StrangerCannot()
        {
            // Spiel eines anderen Erstellers, in dem OwnerId nur mitspielt.
            var game = GivenGame();
            game.CreatedByUserId = 77;

            var state = await _sut.GetStateAsync(OwnerId, GameId);
            var ex = await Assert.ThrowsAsync<GameException>(() => _sut.GetStateAsync(999, GameId));

            Assert.Equal(GameId, state.GameId);
            Assert.Equal(GameErrorTypeEnum.GameNotFound, ex.ErrorType);
        }

        [Fact]
        public async Task Throw_ByNonOwner_IsNotFound()
        {
            var game = GivenGame();

            var ex = await Assert.ThrowsAsync<GameException>(() => _sut.ThrowAsync(5, GameId, new ThrowRequest
            {
                ThrowId = Guid.NewGuid(), ParticipantId = UserParticipant, ExpectedVersion = game.Version, Segment = 20, Multiplier = 3
            }));

            Assert.Equal(GameErrorTypeEnum.GameNotFound, ex.ErrorType);
        }

        // ---------------- Würfe

        [Fact]
        public async Task Throw_Accepted_PersistsDartAndVersion()
        {
            var game = GivenGame();

            var response = await ThrowAsync(game, UserParticipant, Dart.T(20));

            Assert.Equal(ThrowStatusEnum.Accepted, response.Status);
            var dart = Assert.Single(game.Darts);
            Assert.Equal((20, 3, 1L, true), (dart.Segment, dart.Multiplier, dart.Sequence, dart.StartsTurn));
            Assert.Equal(1, game.Version);
            Assert.Equal(241, response.State.Participants[0].Remaining);
            await _uow.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Throw_SameThrowIdTwice_IsDuplicate_NotSavedAgain()
        {
            var game = GivenGame();
            var throwId = Guid.NewGuid();
            await ThrowAsync(game, UserParticipant, Dart.T(20), throwId);

            var retry = await _sut.ThrowAsync(OwnerId, GameId, new ThrowRequest
            {
                ThrowId = throwId, ParticipantId = UserParticipant, ExpectedVersion = 0, Segment = 20, Multiplier = 3
            });

            Assert.Equal(ThrowStatusEnum.Duplicate, retry.Status);
            Assert.Single(game.Darts);
            await _uow.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Throw_NotYourTurn_IsRejected_NothingSaved()
        {
            var game = GivenGame();

            var response = await ThrowAsync(game, GuestParticipant, Dart.T(20));

            Assert.Equal(ThrowStatusEnum.Rejected, response.Status);
            Assert.Equal(ThrowRejectReasonEnum.NotYourTurn, response.RejectReason);
            Assert.Empty(game.Darts);
            await _uow.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Throw_ConcurrentSave_ReturnsConflict()
        {
            var game = GivenGame();
            _uow.UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
                .Returns<int>(_ => throw new ConcurrencyConflictException("parallel", new Exception()));

            var response = await ThrowAsync(game, UserParticipant, Dart.T(20));

            Assert.Equal(ThrowStatusEnum.Conflict, response.Status);
            Assert.Equal(0, response.State.Version);
            Assert.Null(response.Dart);
        }

        [Fact]
        public async Task Undo_MarksDartAsRevokedByUser()
        {
            var game = GivenGame();
            await ThrowsAsync(game, UserParticipant, "T20 T20");

            var response = await _sut.UndoAsync(OwnerId, GameId, new VersionRequest { ExpectedVersion = game.Version });

            Assert.Equal(ThrowStatusEnum.Accepted, response.Status);
            var revoked = game.Darts.Single(d => d.Sequence == 2);
            Assert.Equal(3, revoked.RevokedAtVersion);
            Assert.Equal(OwnerId, revoked.RevokedByUserId);
            Assert.Equal(241, response.State.Participants[0].Remaining);
        }

        // ---------------- Statistik

        [Fact]
        public async Task LegWon_WritesStatsForRegisteredUserOnly_UndoRemovesThem()
        {
            var game = GivenGame();
            await ThrowsAsync(game, UserParticipant, "T20 T20 T20");
            await ThrowsAsync(game, GuestParticipant, "Miss Miss Miss");
            await ThrowsAsync(game, UserParticipant, "T20 T20 S1");     // 301 Straight-Out -> Leg gewonnen

            var stats = Assert.Single(_storedStats);
            Assert.Equal((UserParticipant, OwnerId, 1, true), (stats.ParticipantId, stats.UserId, stats.LegNumber, stats.Won));
            Assert.Equal(301, stats.PointsScored);
            Assert.Equal(1, stats.Count180);
            Assert.Equal(121, stats.CheckoutScore);

            await _sut.UndoAsync(OwnerId, GameId, new VersionRequest { ExpectedVersion = game.Version });

            Assert.Empty(_storedStats);
        }

        [Fact]
        public async Task MatchWon_SetsStatusAndWinner_UndoReopens()
        {
            var game = GivenGame();
            for (var leg = 0; leg < 5 && game.Status != GameStatusEnum.Finished; leg++)
            {
                // Starter gewinnt jedes Leg: Leg 1,3,5 Benutzer, Leg 2,4 Gast
                var starter = leg % 2 == 0 ? UserParticipant : GuestParticipant;
                var other = leg % 2 == 0 ? GuestParticipant : UserParticipant;
                await ThrowsAsync(game, starter, "T20 T20 T20");
                await ThrowsAsync(game, other, "Miss Miss Miss");
                await ThrowsAsync(game, starter, "T20 T20 S1");
            }

            Assert.Equal(GameStatusEnum.Finished, game.Status);
            Assert.Equal(UserParticipant, game.WinnerParticipantId);
            Assert.NotNull(game.FinishedAt);

            await _sut.UndoAsync(OwnerId, GameId, new VersionRequest { ExpectedVersion = game.Version });

            Assert.Equal(GameStatusEnum.InProgress, game.Status);
            Assert.Null(game.WinnerParticipantId);
            Assert.Null(game.FinishedAt);
        }

        // ---------------- Bot

        [Fact]
        public async Task BotThrow_WhenHumanOnTurn_ThrowsNotBotTurn()
        {
            var game = GivenGame(withBot: true);

            var ex = await Assert.ThrowsAsync<GameException>(() =>
                _sut.BotThrowAsync(OwnerId, GameId, new VersionRequest { ExpectedVersion = game.Version }));

            Assert.Equal(GameErrorTypeEnum.NotBotTurn, ex.ErrorType);
        }

        [Fact]
        public async Task BotThrow_ThrowsExactlyOneDartForBot()
        {
            var game = GivenGame(withBot: true);
            await ThrowsAsync(game, UserParticipant, "S1 S1 S1");
            await ThrowsAsync(game, GuestParticipant, "S1 S1 S1");
            _bot.ChooseTarget(Arg.Any<GameState>(), 2).Returns(Dart.T(20));
            _bot.Throw(Dart.T(20), 3).Returns(Dart.S(20));

            var response = await _sut.BotThrowAsync(OwnerId, GameId, new VersionRequest { ExpectedVersion = game.Version });

            Assert.Equal(ThrowStatusEnum.Accepted, response.Status);
            var dart = game.Darts.OrderBy(d => d.Sequence).Last();
            Assert.Equal((BotParticipant, 20, 1), (dart.ParticipantId, dart.Segment, dart.Multiplier));
            Assert.Equal(281, response.State.Participants[2].Remaining);
            Assert.True(response.State.IsBotTurn);
            Assert.Equal(1, response.State.DartsInCurrentTurn);
        }

        [Fact]
        public async Task Create_WithBotKey_StoresProfileSnapshot()
        {
            GameEntity? added = null;
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                added = g;
                g.Id = GameId;
                foreach (var participant in g.Participants)
                {
                    participant.Id = 10 + participant.Order;
                }
            }), Arg.Any<CancellationToken>());

            var dto = await _sut.CreateGameAsync(OwnerId, Request(Guest("Tom"), new CreateParticipantRequest { Type = ParticipantTypeEnum.Bot, BotKey = "Choker" }));

            var bot = added!.Participants.Single(p => p.Type == ParticipantTypeEnum.Bot);
            Assert.Equal(("choker", "The Choker", 3), (bot.BotKey, bot.BotName, bot.BotLevel));
            Assert.Equal("choker", BotProfileJson.Deserialize(bot.BotProfileJson)!.Key);
            Assert.Equal("The Choker", dto.Participants[1].Name);
            Assert.Equal("choker", dto.Participants[1].BotKey);
        }

        [Fact]
        public async Task Create_WithOwnBot_SnapshotsCurrentProfile_ForeignBotIsInvalid()
        {
            var own = new Shared.Models.Entities.Bot.BotEntity
            {
                Id = 42, OwnerUserId = OwnerId, Name = "Mini-Me", BaseBotKey = "finisher",
                ProfileJson = BotProfileJson.Serialize(new SystemBotCatalog().Find("finisher")! with { Key = "own-", Name = "alt" })
            };
            var foreign = new Shared.Models.Entities.Bot.BotEntity { Id = 43, OwnerUserId = 999, Name = "Fremd", BaseBotKey = "rookie", ProfileJson = "{}" };
            _uow.Bots.GetByIdAsync(42, Arg.Any<CancellationToken>()).Returns(own);
            _uow.Bots.GetByIdAsync(43, Arg.Any<CancellationToken>()).Returns(foreign);
            GameEntity? added = null;
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                // Simuliert die Id-Vergabe der Datenbank beim Speichern.
                added = g;
                g.Id = GameId;
                foreach (var participant in g.Participants)
                {
                    participant.Id = 10 + participant.Order;
                }
            }), Arg.Any<CancellationToken>());

            await _sut.CreateGameAsync(OwnerId, Request(Guest("Tom"), new CreateParticipantRequest { Type = ParticipantTypeEnum.Bot, BotId = 42 }));
            var ex = await Assert.ThrowsAsync<GameException>(() =>
                _sut.CreateGameAsync(OwnerId, Request(Guest("Tom"), new CreateParticipantRequest { Type = ParticipantTypeEnum.Bot, BotId = 43 })));

            var bot = added!.Participants.Single(p => p.Type == ParticipantTypeEnum.Bot);
            Assert.Equal((42L, "own-42", "Mini-Me"), (bot.BotId!.Value, bot.BotKey, bot.BotName));
            Assert.Equal("Mini-Me", BotProfileJson.Deserialize(bot.BotProfileJson)!.Name);
            Assert.Equal(GameErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }

        [Fact]
        public async Task Create_WithUnknownBotKey_IsInvalid()
        {
            var ex = await Assert.ThrowsAsync<GameException>(() =>
                _sut.CreateGameAsync(OwnerId, Request(Guest("Tom"), new CreateParticipantRequest { Type = ParticipantTypeEnum.Bot, BotKey = "nobody" })));

            Assert.Equal(GameErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }

        [Fact]
        public async Task BotThrow_WithProfile_UsesBrainInsteadOfLegacyBot()
        {
            var game = GivenGame(withBot: true);
            var bot = game.Participants.Single(p => p.Id == BotParticipant);
            bot.BotKey = "scorer";
            bot.BotProfileJson = BotProfileJson.Serialize(new SystemBotCatalog().Find("scorer")!);
            await ThrowsAsync(game, UserParticipant, "S1 S1 S1");
            await ThrowsAsync(game, GuestParticipant, "S1 S1 S1");
            _brain.NextDart(Arg.Any<BotContext>()).Returns(Dart.T(20));

            var response = await _sut.BotThrowAsync(OwnerId, GameId, new VersionRequest { ExpectedVersion = game.Version });

            Assert.Equal(ThrowStatusEnum.Accepted, response.Status);
            Assert.Equal(241, response.State.Participants[2].Remaining);
            _brain.Received(1).NextDart(Arg.Is<BotContext>(c => c.Profile.Key == "scorer" && c.ParticipantIndex == 2));
            _bot.DidNotReceive().Throw(Arg.Any<Dart>(), Arg.Any<int>());
        }

        [Fact]
        public void BotSeed_IsDeterministicAndDependsOnPosition()
        {
            Assert.Equal(GameLogic.BotSeed(1, 5, 12), GameLogic.BotSeed(1, 5, 12));
            Assert.NotEqual(GameLogic.BotSeed(1, 5, 12), GameLogic.BotSeed(1, 6, 12));
        }

        [Fact]
        public async Task BotThrow_StaleVersion_IsConflict_NoDoubleThrow()
        {
            var game = GivenGame(withBot: true);
            await ThrowsAsync(game, UserParticipant, "S1 S1 S1");
            await ThrowsAsync(game, GuestParticipant, "S1 S1 S1");
            _bot.ChooseTarget(Arg.Any<GameState>(), Arg.Any<int>()).Returns(Dart.T(20));
            _bot.Throw(Arg.Any<Dart>(), Arg.Any<int>()).Returns(Dart.S(20));
            var version = game.Version;

            await _sut.BotThrowAsync(OwnerId, GameId, new VersionRequest { ExpectedVersion = version });
            var retry = await _sut.BotThrowAsync(OwnerId, GameId, new VersionRequest { ExpectedVersion = version });

            Assert.Equal(ThrowStatusEnum.Conflict, retry.Status);
            Assert.Equal(7, game.Darts.Count);
        }

        [Fact]
        public async Task Create_SegmentTraining_MapsModeSpecificState()
        {
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                g.Id = GameId;
                foreach (var participant in g.Participants)
                {
                    participant.Id = 10 + participant.Order;
                }
            }), Arg.Any<CancellationToken>());

            var dto = await _sut.CreateGameAsync(OwnerId, new CreateGameRequest
            {
                Mode = GameModeEnum.SegmentTraining,
                SegmentTraining = new SegmentTrainingSettingsDto { TargetSegment = 20, TargetMultiplier = 3, DartCount = 30 },
                Participants = [Guest("Tom")]
            });

            Assert.Equal(20, dto.SegmentTraining!.TargetSegment);
            Assert.Equal(30, dto.Participants[0].DartsRemaining);
            Assert.Equal(0, dto.Participants[0].Score);
            Assert.Null(dto.Participants[0].Remaining);
        }

        [Fact]
        public async Task Create_ModeWithoutRequiredSettings_IsInvalid()
        {
            var ex = await Assert.ThrowsAsync<GameException>(() => _sut.CreateGameAsync(OwnerId, new CreateGameRequest
            {
                Mode = GameModeEnum.Cricket,
                Participants = [Guest("Tom")]
            }));

            Assert.Equal(GameErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }
    }
}
