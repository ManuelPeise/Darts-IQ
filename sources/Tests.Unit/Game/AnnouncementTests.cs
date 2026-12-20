using Logic.Bots;
using Logic.Game;
using Logic.Game.Announcements;
using Logic.Game.Engine;
using Logic.Game.Stats;
using Shared.Enums;
using Shared.Interfaces.Logic.Bots;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Device;
using Shared.Models.Entities.Game;
using Shared.Models.External.Game;
using Shared.Models.Internal.Game;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Game
{
    /// <summary>Ansagen eines Spiels am Board mit Handeingabe. Tom gegen Ben, 301 Straight Out, First to 3.</summary>
    public class AnnouncementTests
    {
        private const long DeviceId = 30;
        private const long GameId = 300;

        private readonly FakeUnitOfWork _uow = new();
        private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 18, 0, 0, TimeSpan.Zero));
        private readonly GameActor _board = GameActor.Device(DeviceId);
        private readonly GameLogic _sut;
        private GameEntity _game = null!;

        public AnnouncementTests()
        {
            _sut = new GameLogic(_uow.UnitOfWork, new ThrowEngine(), Substitute.For<IBotPlayer>(), Substitute.For<IBotBrain>(), new SystemBotCatalog(),
                Substitute.For<IBotLearning>(), new X01StatsCalculator(), Substitute.For<IGameNotifier>(), Substitute.For<IPresenceTracker>(), _time);
        }

        private async Task<GameStateDto> Start(GameActor? actor = null, GameInputModeEnum inputMode = GameInputModeEnum.Manual, GameModeEnum mode = GameModeEnum.X01)
        {
            await _uow.Games.AddAsync(Arg.Do<GameEntity>(g =>
            {
                _game = g;
                g.Id = GameId;
                foreach (var p in g.Participants) p.Id = 40 + p.Order;
            }), Arg.Any<CancellationToken>());
            var state = await _sut.CreateGameAsync(actor ?? _board, new CreateGameRequest
            {
                Mode = mode,
                InputMode = inputMode,
                X01 = new X01SettingsDto { StartScore = 301, OutMode = X01OutModeEnum.Straight, LegsToWin = 3 },
                Cricket = new CricketSettingsDto { LegsToWin = 3 },
                Participants = [new CreateParticipantRequest { Type = ParticipantTypeEnum.Guest, GuestName = "Tom" }, new CreateParticipantRequest { Type = ParticipantTypeEnum.Guest, GuestName = "Ben" }]
            });
            _uow.Games.GetWithDetailsAsync(GameId, Arg.Any<CancellationToken>()).Returns(_game);
            _uow.Games.GetAnnouncementsAsync(GameId, Arg.Any<int>(), Arg.Any<CancellationToken>())
                .Returns(call => _game.Announcements.Where(a => a.Sequence > call.Arg<int>()).OrderBy(a => a.Sequence).ToList());
            return state;
        }

        private async Task Throw(string darts)
        {
            foreach (var text in darts.Split(' '))
            {
                var state = await _sut.GetStateAsync(_board, GameId);
                var dart = Dart.Parse(text);
                await _sut.ThrowAsync(_board, GameId, new ThrowRequest
                {
                    ThrowId = Guid.NewGuid(), ParticipantId = state.CurrentParticipantId!.Value, ExpectedVersion = state.Version, Segment = dart.Segment, Multiplier = dart.Multiplier
                });
            }
        }

        /// <summary>Texte ab dieser Nummer.</summary>
        private string Said(int after = 0) => string.Join(" | ", _game.Announcements.Where(a => a.Sequence > after).OrderBy(a => a.Sequence).Select(a => a.Text));

        [Fact]
        public async Task Start_AnnouncesStarterAndRest()
        {
            var state = await Start();

            Assert.Equal("Game On! | Tom, throw first! | Tom, you require 301.", Said());
            Assert.Equal(3, state.AnnouncementCount);
        }

        [Fact]
        public async Task Turn_AnnouncedOnceAfterThirdDart()
        {
            await Start();
            await Throw("T20 S20");
            Assert.Equal("", Said(3));

            await Throw("S1");
            Assert.Equal("Eighty-one | Ben, you require 301.", Said(3));

            await Throw("Miss Miss Miss");
            Assert.Equal("No score | Tom, you require 220.", Said(5));
        }

        [Fact]
        public async Task Bust_ReplacesScore_AlsoBeforeThirdDart()
        {
            await Start();
            await Throw("T20 T20 T20 Miss Miss Miss T20 Miss Miss Miss Miss Miss"); // Tom: Rest 61
            var before = _game.AnnouncementCount;

            await Throw("T20 T20");

            Assert.Equal("Bust! | Ben, you require 301.", Said(before));
        }

        private async Task TomWinsLeg(bool tomStarts)
        {
            if (!tomStarts) await Throw("Miss Miss Miss");
            await Throw("T20 T20 T20 Miss Miss Miss T20 T20 S1");
        }

        [Fact]
        public async Task Leg_ReplacesScore_AndCallsNextStarter()
        {
            await Start();
            var task = TomWinsLeg(true);
            await task;

            Assert.EndsWith("Game shot! Tom! | Ben, you require 301.", Said());
        }

        [Fact]
        public async Task Match_IsLastAnnouncement()
        {
            await Start();
            await TomWinsLeg(true);
            await TomWinsLeg(false);
            var before = _game.AnnouncementCount;
            await Throw("T20 T20 T20 Miss Miss Miss T20 T20");
            var last = _game.AnnouncementCount;
            Assert.True(last > before);

            await Throw("S1");

            Assert.Equal("Game shot and the match! Tom!", Said(last));
            Assert.Equal(AnnouncementKindEnum.MatchWon, _game.Announcements.Last().Kind);
        }

        [Fact]
        public async Task UndoRedo_SameResult_IsNotRepeated_ButCorrectionIs()
        {
            await Start();
            await Throw("S1 S1 S1");
            var said = _game.AnnouncementCount;

            await _sut.UndoAsync(_board, GameId, new VersionRequest { ExpectedVersion = _game.Version });
            await _sut.RedoAsync(_board, GameId, new VersionRequest { ExpectedVersion = _game.Version });
            Assert.Equal("", Said(said));

            await _sut.UndoAsync(_board, GameId, new VersionRequest { ExpectedVersion = _game.Version });
            await Throw("S5");
            Assert.Equal("Seven | Ben, you require 301.", Said(said));
        }

        [Fact]
        public async Task Cricket_CallsOnlyPlayers()
        {
            await Start(mode: GameModeEnum.Cricket);
            await Throw("T20 S1 S1");

            Assert.Equal("Game On! | Tom, throw first! | Ben to throw", Said());
        }

        [Fact]
        public async Task OwnPhone_HasNoCaller()
        {
            await Start(GameActor.User(1));

            Assert.Equal("", Said());
        }

        [Fact]
        public async Task EachSpeaker_GetsOnlyItsAnnouncements_EvenAfterSwitch()
        {
            _uow.BoardSensors.GetByDeviceAsync(DeviceId, Arg.Any<CancellationToken>()).Returns(new BoardSensorEntity { Id = 1, DeviceId = DeviceId });
            await Start(inputMode: GameInputModeEnum.Automatic);
            foreach (var a in _game.Announcements) a.CreatedAt = _time.Now.UtcDateTime;

            Assert.Empty((await _sut.GetAnnouncementsAsync(_board, GameId, 0)).Items);
            Assert.Equal(3, (await _sut.GetAnnouncementsAsync(_board, GameId, 0, GameInputModeEnum.Automatic)).Items.Count);

            var state = await _sut.SetInputModeAsync(_board, GameId, GameInputModeEnum.Manual);
            Assert.Equal(GameInputModeEnum.Manual, state.InputMode);
            await Throw("S1 S1 S1");
            foreach (var a in _game.Announcements) a.CreatedAt = _time.Now.UtcDateTime;

            var browser = await _sut.GetAnnouncementsAsync(_board, GameId, 0);
            Assert.Equal("Three | Ben, you require 301.", string.Join(" | ", browser.Items.Select(i => i.Text)));
            Assert.Equal(5, browser.Cursor);
            Assert.Empty((await _sut.GetAnnouncementsAsync(_board, GameId, 3, GameInputModeEnum.Automatic)).Items);
        }

        [Fact]
        public async Task OldAnnouncements_AreSkipped_ButCursorMoves()
        {
            await Start();
            foreach (var a in _game.Announcements) a.CreatedAt = _time.Now.UtcDateTime - AnnouncementRules.MaxAge - TimeSpan.FromSeconds(1);

            var result = await _sut.GetAnnouncementsAsync(_board, GameId, 0);

            Assert.Empty(result.Items);
            Assert.Equal(3, result.Cursor);
        }

        [Fact]
        public async Task Automatic_WithoutCamera_IsRejected()
        {
            var ex = await Assert.ThrowsAsync<GameException>(() => Start(inputMode: GameInputModeEnum.Automatic));

            Assert.Equal(GameErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }

        [Theory]
        [InlineData(26, "Twenty-six")]
        [InlineData(60, "Sixty")]
        [InlineData(11, "Eleven")]
        [InlineData(100, "One hundred")]
        [InlineData(121, "One hundred and twenty-one")]
        [InlineData(140, "One hundred and forty")]
        [InlineData(180, "One hundred and eighty")]
        public void InWords_IsBritish(int score, string expected) => Assert.Equal(expected, AnnouncementBuilder.InWords(score));
    }
}
