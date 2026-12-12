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
using Shared.Models.External.Game;
using Shared.Models.Internal.Game;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Game
{
    /// <summary>Spiele mit mehreren Spielern mit Konto: jeder nur seine eigenen Darts, Aufgeben, Zeitüberschreitung.</summary>
    public class OnlineGameLogicTests
    {
        private const long HostId = 1;
        private const long GuestId = 2;
        private const long GameId = 200;
        private const long HostParticipant = 20;
        private const long GuestParticipant = 21;

        private static readonly DateTimeOffset Start = new(2026, 12, 9, 21, 0, 0, TimeSpan.Zero);

        private readonly FakeUnitOfWork _uow = new();
        private readonly IGameNotifier Notifier = Substitute.For<IGameNotifier>();
        private readonly IPresenceTracker Presence = Substitute.For<IPresenceTracker>();
        private readonly FixedTimeProvider Time = new(Start);
        private readonly GameLogic _sut;

        public OnlineGameLogicTests()
        {
            _sut = new GameLogic(_uow.UnitOfWork, new ThrowEngine(), Substitute.For<IBotPlayer>(), Substitute.For<IBotBrain>(), new SystemBotCatalog(), Substitute.For<IBotLearning>(), new X01StatsCalculator(), Notifier, Presence, Time);
        }

        private GameEntity GivenGame(GameKindEnum kind = GameKindEnum.Match)
        {
            var game = new GameEntity
            {
                Id = GameId,
                Mode = GameModeEnum.X01,
                Kind = kind,
                SettingsJson = GameSettingsSerializer.Serialize(new X01Settings { StartScore = 301, OutMode = X01OutModeEnum.Straight, LegsToWin = 3 }),
                CreatedByUserId = HostId
            };
            game.Participants.Add(new GameParticipantEntity { Id = HostParticipant, Order = 0, Type = ParticipantTypeEnum.User, UserId = HostId, User = TestUsers.Create(id: HostId) });
            game.Participants.Add(new GameParticipantEntity { Id = GuestParticipant, Order = 1, Type = ParticipantTypeEnum.User, UserId = GuestId, User = TestUsers.Create(id: GuestId) });
            _uow.Games.GetWithDetailsAsync(GameId, Arg.Any<CancellationToken>()).Returns(game);
            return game;
        }

        /// <summary>Host (Konto) gegen einen Gast – der Host gibt die Darts des Gasts ein.</summary>
        private GameEntity GivenGameWithGuestOpponent()
        {
            var game = GivenGame();
            var guest = game.Participants.Single(p => p.Id == GuestParticipant);
            guest.Type = ParticipantTypeEnum.Guest;
            guest.UserId = null;
            guest.User = null;
            guest.GuestName = "Tom";
            return game;
        }

        private Task<ThrowResponseDto> Throw(GameEntity game, long userId, long participantId, string dart = "T20")
        {
            var d = Dart.Parse(dart);
            return _sut.ThrowAsync(userId, GameId, new ThrowRequest
            {
                ThrowId = Guid.NewGuid(),
                ParticipantId = participantId,
                ExpectedVersion = game.Version,
                Segment = d.Segment,
                Multiplier = d.Multiplier
            });
        }

        [Fact]
        public async Task Throw_OwnDartAsNonCreator_IsAccepted()
        {
            var game = GivenGame();
            await Throw(game, HostId, HostParticipant);
            await Throw(game, HostId, HostParticipant);
            await Throw(game, HostId, HostParticipant);

            var response = await Throw(game, GuestId, GuestParticipant);

            Assert.Equal(ThrowStatusEnum.Accepted, response.Status);
        }

        [Fact]
        public async Task Throw_ForOtherPlayer_ThrowsNotAllowed()
        {
            var game = GivenGame();

            var ex = await Assert.ThrowsAsync<GameException>(() => Throw(game, GuestId, HostParticipant));

            Assert.Equal(GameErrorTypeEnum.NotAllowed, ex.ErrorType);
        }

        [Fact]
        public async Task Throw_GuestDarts_OnlyCreatorMayEnter()
        {
            var game = GivenGameWithGuestOpponent();
            await Throw(game, HostId, HostParticipant);
            await Throw(game, HostId, HostParticipant);
            await Throw(game, HostId, HostParticipant);

            var byCreator = await Throw(game, HostId, GuestParticipant, "S1");
            var stranger = await Assert.ThrowsAsync<GameException>(() => Throw(game, GuestId, GuestParticipant));

            Assert.Equal(ThrowStatusEnum.Accepted, byCreator.Status);
            Assert.Equal(GameErrorTypeEnum.GameNotFound, stranger.ErrorType); // kein Teilnehmer → Spiel nicht sichtbar
        }

        [Fact]
        public async Task BotThrow_ByNonCreator_ThrowsNotAllowed()
        {
            GivenGame();

            var ex = await Assert.ThrowsAsync<GameException>(() => _sut.BotThrowAsync(GuestId, GameId, new VersionRequest { ExpectedVersion = 0 }));

            Assert.Equal(GameErrorTypeEnum.NotAllowed, ex.ErrorType);
        }

        [Fact]
        public async Task Undo_OtherPlayersDart_ThrowsNotAllowed()
        {
            var game = GivenGame();
            await Throw(game, HostId, HostParticipant);

            var ex = await Assert.ThrowsAsync<GameException>(() => _sut.UndoAsync(GuestId, GameId, new VersionRequest { ExpectedVersion = game.Version }));
            var own = await _sut.UndoAsync(HostId, GameId, new VersionRequest { ExpectedVersion = game.Version });

            Assert.Equal(GameErrorTypeEnum.NotAllowed, ex.ErrorType);
            Assert.Equal(ThrowStatusEnum.Accepted, own.Status);
        }

        [Fact]
        public async Task Forfeit_OpponentWinsAndGameIsLocked()
        {
            var game = GivenGame();
            await Throw(game, HostId, HostParticipant);

            var dto = await _sut.ForfeitAsync(HostId, GameId);

            Assert.Equal(GameStatusEnum.Finished, dto.Status);
            Assert.Equal(GameEndReasonEnum.Forfeit, dto.EndReason);
            Assert.Equal(GuestParticipant, dto.WinnerParticipantId);
            Assert.False(dto.CanUndo);

            var ex = await Assert.ThrowsAsync<GameException>(() => Throw(game, HostId, HostParticipant));
            Assert.Equal(GameErrorTypeEnum.GameOver, ex.ErrorType);
        }

        [Fact]
        public async Task Throw_Online_NotifiesGameAndBothPlayers()
        {
            var game = GivenGame();

            await Throw(game, HostId, HostParticipant);

            await Notifier.Received(1).GameChangedAsync(Arg.Is<GameStateDto>(s => s.GameId == GameId && s.Version == 1), Arg.Any<CancellationToken>());
            await Notifier.Received(1).OnlineChangedAsync(
                Arg.Is<IEnumerable<long>>(ids => ids.SequenceEqual(new[] { HostId, GuestId })),
                Arg.Any<long?>(), GameId, Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ClaimTimeout_OpponentAtTurnLongEnoughOffline_Wins()
        {
            var game = GivenGame();
            await Throw(game, HostId, HostParticipant);
            await Throw(game, HostId, HostParticipant);
            await Throw(game, HostId, HostParticipant); // Gast ist am Zug
            Presence.OfflineSince(GuestId).Returns(Start.UtcDateTime - GameLogic.DisconnectTimeout);

            var dto = await _sut.ClaimTimeoutWinAsync(HostId, GameId);

            Assert.Equal(GameEndReasonEnum.Timeout, dto.EndReason);
            Assert.Equal(HostParticipant, dto.WinnerParticipantId);
        }

        [Fact]
        public async Task ClaimTimeout_TooEarlyOrOpponentOnline_ThrowsNotAllowed()
        {
            var game = GivenGame();
            await Throw(game, HostId, HostParticipant);
            await Throw(game, HostId, HostParticipant);
            await Throw(game, HostId, HostParticipant);

            Presence.OfflineSince(GuestId).Returns((DateTime?)null);
            var online = await Assert.ThrowsAsync<GameException>(() => _sut.ClaimTimeoutWinAsync(HostId, GameId));

            Presence.OfflineSince(GuestId).Returns(Start.UtcDateTime.AddMinutes(-4));
            var tooEarly = await Assert.ThrowsAsync<GameException>(() => _sut.ClaimTimeoutWinAsync(HostId, GameId));

            Assert.Equal(GameErrorTypeEnum.NotAllowed, online.ErrorType);
            Assert.Equal(GameErrorTypeEnum.NotAllowed, tooEarly.ErrorType);
        }

        [Fact]
        public async Task ClaimTimeout_WhenIAmAtTurn_ThrowsNotAllowed()
        {
            GivenGame();
            Presence.OfflineSince(GuestId).Returns(Start.UtcDateTime.AddHours(-1));

            var ex = await Assert.ThrowsAsync<GameException>(() => _sut.ClaimTimeoutWinAsync(HostId, GameId));

            Assert.Equal(GameErrorTypeEnum.NotAllowed, ex.ErrorType);
        }

        [Fact]
        public async Task Forfeit_AgainstGuest_ThrowsNotAllowed()
        {
            GivenGameWithGuestOpponent();

            var ex = await Assert.ThrowsAsync<GameException>(() => _sut.ForfeitAsync(HostId, GameId));

            Assert.Equal(GameErrorTypeEnum.NotAllowed, ex.ErrorType);
        }

        [Fact]
        public void ValidateOnlineSettings_TrainingOnlyModes_AreRejected()
        {
            var ex = Assert.Throws<GameException>(() => _sut.ValidateOnlineSettings(GameModeEnum.Bobs27, null, null));
            Assert.Equal(GameErrorTypeEnum.InvalidSetup, ex.ErrorType);
            _sut.ValidateOnlineSettings(GameModeEnum.AroundTheClock, null, null);
        }

        [Fact]
        public async Task CreateOnlineGame_CreatesOnlineKindWithUsersInOrder()
        {
            _uow.Users.GetByIdAsync(HostId, Arg.Any<CancellationToken>()).Returns(TestUsers.Create(id: HostId));
            _uow.Users.GetByIdAsync(GuestId, Arg.Any<CancellationToken>()).Returns(TestUsers.Create(id: GuestId));
            GameEntity? added = null;
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                // Simuliert die Id-Vergabe der Datenbank beim Speichern.
                added = g;
                g.Id = GameId;
                foreach (var participant in g.Participants)
                {
                    participant.Id = 30 + participant.Order;
                }
            }), Arg.Any<CancellationToken>());

            await _sut.CreateOnlineGameAsync(new OnlineGameSetup(HostId, GameModeEnum.Cricket, null, new CricketSettingsDto { LegsToWin = 3 }, [HostId, GuestId], 1));

            Assert.NotNull(added);
            Assert.Equal(GameKindEnum.Match, added!.Kind);
            Assert.Equal(1, added.StartingParticipantIndex);
            Assert.Equal(new long?[] { HostId, GuestId }, added.Participants.OrderBy(p => p.Order).Select(p => p.UserId));
        }
    }
}
