using Logic.Bots;
using Shared.Enums;
using Shared.Models.Entities.Device;
using Shared.Models.Internal.Game;
using Shared.Models.Entities.Bot;
using Shared.Models.External.Bot;
using Shared.Models.Internal.Bot;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Bots
{
    public class BotLogicTests
    {
        private const long OwnerId = 1;
        private const long OtherId = 2;

        private readonly FakeUnitOfWork _uow = new();
        private readonly BotLogic _sut;
        private BotEntity? _added;

        public BotLogicTests()
        {
            _sut = new BotLogic(new SystemBotCatalog(), _uow.UnitOfWork, Substitute.For<Shared.Interfaces.Logic.Game.IGameStateProvider>());
            _uow.Bots.When(r => r.AddAsync(Arg.Any<BotEntity>(), Arg.Any<CancellationToken>()))
                .Do(ci =>
                {
                    _added = ci.Arg<BotEntity>();
                    _added.Id = 42;
                });
        }

        private static BotPersonalityDto Personality(int each) => new()
        {
            Consistency = each, PressureResistance = each, Confidence = each, Aggression = each,
            Focus = each, Resilience = each, ClutchFactor = each, Adaptability = each
        };

        private BotEntity GivenBot(long owner = OwnerId)
        {
            var entity = new BotEntity
            {
                Id = 42, OwnerUserId = owner, Name = "Mini-Me", BaseBotKey = "scorer",
                ProfileJson = BotProfileJson.Serialize(new SystemBotCatalog().Find("scorer")! with { Key = "own-", Name = "Mini-Me" })
            };
            _uow.Bots.GetByIdAsync(42, Arg.Any<CancellationToken>()).Returns(entity);
            return entity;
        }

        [Fact]
        public async Task Create_TakesSkillFromTemplate_AndFitsPersonalityIntoBudget()
        {
            // Der Professional liegt über dem Budget (585) – seine Persönlichkeit wird anteilig gekürzt.
            var dto = await _sut.CreateAsync(OwnerId, new CreateBotRequest { Name = " Mini-Me ", BaseBotKey = "professional" });

            Assert.Equal(("own-42", 42L, "professional", "Mini-Me"), (dto.Key, dto.Id!.Value, dto.BaseBotKey, dto.Name));
            Assert.Equal(82, dto.Skill.Overall);
            var p = dto.Personality;
            Assert.True(p.Consistency + p.PressureResistance + p.Confidence + p.Aggression + p.Focus + p.Resilience + p.ClutchFactor + p.Adaptability <= BotRules.PersonalityBudget);
            Assert.Equal(OwnerId, _added!.OwnerUserId);
        }

        [Fact]
        public async Task Create_OverBudget_IsInvalid()
        {
            var ex = await Assert.ThrowsAsync<BotException>(() =>
                _sut.CreateAsync(OwnerId, new CreateBotRequest { Name = "Max", BaseBotKey = "rookie", Personality = Personality(60) }));

            Assert.Equal(BotErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }

        [Fact]
        public async Task Create_LimitReached()
        {
            _uow.Bots.CountOwnedAsync(OwnerId, Arg.Any<CancellationToken>()).Returns(BotRules.MaxBotsPerOwner);

            var ex = await Assert.ThrowsAsync<BotException>(() =>
                _sut.CreateAsync(OwnerId, new CreateBotRequest { Name = "Max", BaseBotKey = "rookie" }));

            Assert.Equal(BotErrorTypeEnum.LimitReached, ex.ErrorType);
        }

        [Fact]
        public async Task Update_ChangesNameAndPersonality_AndBumpsVersion()
        {
            var entity = GivenBot();

            var dto = await _sut.UpdateAsync(OwnerId, 42, new UpdateBotRequest { Name = "Ice", Personality = Personality(55) });

            Assert.Equal(("Ice", 2, 55), (dto.Name, entity.ProfileVersion, dto.Personality.PressureResistance));
            Assert.Equal(88, dto.Skill.Scoring);
        }

        [Fact]
        public async Task ForeignBot_IsNotFound()
        {
            GivenBot(owner: OtherId);

            var ex = await Assert.ThrowsAsync<BotException>(() => _sut.DeleteAsync(OwnerId, 42));

            Assert.Equal(BotErrorTypeEnum.BotNotFound, ex.ErrorType);
            _uow.Bots.DidNotReceive().Remove(Arg.Any<BotEntity>());
        }

        [Fact]
        public async Task Style_WithoutGames_IsNotEnough_AndTemplateMeIsRejected()
        {
            _uow.Games.GetFinishedX01WithDartsAsync(OwnerId, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);

            var analysis = await _sut.AnalyseStyleAsync(OwnerId);
            var ex = await Assert.ThrowsAsync<BotException>(() =>
                _sut.CreateAsync(OwnerId, new CreateBotRequest { Name = "Ich", BaseBotKey = BotRules.StyleTemplateKey }));

            Assert.False(analysis.Enough);
            Assert.NotNull(analysis.Message);
            Assert.Equal((BotRules.StyleMinGames, BotRules.StyleMinDarts), (analysis.MinGames, analysis.MinDarts));
            Assert.Equal(BotErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }

        [Fact]
        public async Task Available_ListsOwnBotsFirst_DevicesThoseOfConnectedPlayers()
        {
            var entity = GivenBot();
            _uow.Bots.GetOwnedAsync(OwnerId, Arg.Any<CancellationToken>()).Returns([entity]);

            var mine = await _sut.GetAvailableAsync(GameActor.User(OwnerId));
            var emptyBoard = await _sut.GetAvailableAsync(GameActor.Device(30));
            _uow.InputDevices.GetActiveSessionsAsync(30, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns([new InputDeviceSessionEntity { DeviceId = 30, UserId = OwnerId }]);
            var board = await _sut.GetAvailableAsync(GameActor.Device(30));

            Assert.Equal("own-42", mine[0].Key);
            Assert.Equal(new SystemBotCatalog().SystemBots.Count + 1, mine.Count);
            Assert.DoesNotContain(emptyBoard, b => b.Id != null);
            Assert.Equal(mine.Select(b => b.Key), board.Select(b => b.Key));
        }
    }
}
