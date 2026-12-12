using Logic.Bots;
using Logic.Bots.Learning;
using Logic.Game.Engine;
using Shared.Enums;
using Shared.Models.Entities.Bot;
using Shared.Models.Entities.Game;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Bots
{
    public class BotLearningTests
    {
        private const long BotParticipant = 1;
        private const long GuestParticipant = 2;
        private static readonly SystemBotCatalog Catalog = new();

        private static GameState Replay(params (long Participant, string Darts)[] turns)
        {
            var setup = new GameSetup(new X01Settings { StartScore = 301, OutMode = X01OutModeEnum.Double, LegsToWin = 3 },
                [new ParticipantInfo(BotParticipant, "Bot"), new ParticipantInfo(GuestParticipant, "Gast")]);
            var darts = new List<RecordedDart>();
            foreach (var (participant, text) in turns)
            {
                var first = true;
                foreach (var dart in text.Split(' '))
                {
                    darts.Add(new RecordedDart(Guid.NewGuid(), darts.Count + 1, participant, Dart.Parse(dart), first));
                    first = false;
                }
            }

            return new ThrowEngine().Replay(setup, new ThrowLog(darts, darts.Count));
        }

        /// <summary>Bot gewinnt Leg 1: 180, dann 81 (T20 S20 S1) auf Rest 40, dann D20.</summary>
        private static GameState LegWonOnD20() => Replay(
            (BotParticipant, "T20 T20 T20"), (GuestParticipant, "S1 S1 S1"),
            (BotParticipant, "T20 S20 S1"), (GuestParticipant, "S1 S1 S1"),
            (BotParticipant, "D20"));

        private static BotProfile Template => Catalog.Find("scorer")!;

        [Fact]
        public void Evidence_DerivesAttemptsFromRemaining()
        {
            var evidence = GameEvidenceAnalyzer.Analyse(LegWonOnD20(), BotParticipant);

            Assert.True(evidence.IsX01);
            Assert.Equal((4, 4), (evidence.TrebleAttempts, evidence.TrebleHits));
            Assert.Equal((1, 1), evidence.Doubles[Dart.D(20)]);
            Assert.Equal(1, evidence.LegsWon);
            Assert.False(evidence.Won);
            Assert.Equal((301, 7, 1), (evidence.Points, evidence.Darts, evidence.LegsPlayed));
            Assert.Equal([180, 81, 40], evidence.TurnPoints);
            Assert.Equal([40], evidence.Checkouts);
        }

        [Fact]
        public void Experience_AccumulatesUntilAWholePointIsReached()
        {
            var profile = Template;
            var evidence = new GameEvidence { IsX01 = true };
            var visible = new List<BotChange>();

            for (var i = 0; i < 4; i++)
            {
                var (next, changes) = LearningRules.Apply(profile, Template, evidence);
                profile = next;
                visible.AddRange(changes.Where(c => c.Key == "skill.overall"));
            }

            Assert.Single(visible);
            Assert.Equal(Template.Skill.Overall + 1, profile.Skill.Overall);
            Assert.Equal(4, profile.Learning.GamesPlayed);
        }

        [Fact]
        public void Growth_StopsAtTheTemplateLimit()
        {
            var atLimit = Template with { Skill = Template.Skill with { Overall = Template.Skill.Overall + LearningRules.OverallAbove } };

            var (next, changes) = LearningRules.Apply(atLimit, Template, new GameEvidence { IsX01 = true, Won = true });

            Assert.Equal(atLimit.Skill.Overall, next.Skill.Overall);
            Assert.DoesNotContain(changes, c => c.Key == "skill.overall");
            Assert.Equal(0, next.Learning.Progress["skill.overall"]);
        }

        [Fact]
        public void HitDoubles_BecomeFavorites()
        {
            var evidence = new GameEvidence { IsX01 = true, Doubles = new Dictionary<Dart, (int, int)> { [Dart.D(10)] = (3, 3) } };

            var (next, changes) = LearningRules.Apply(Template, Template, evidence);

            Assert.Equal(1, next.Skill.FieldModifiers["D10"]);
            Assert.Contains(changes, c => c.Key == "field.D10" && c.To == 1);
        }

        [Fact]
        public void Losses_WeighLessThanWins()
        {
            var lost = Template;
            var won = Template;
            for (var i = 0; i < 5; i++)
            {
                lost = LearningRules.Apply(lost, Template, new GameEvidence { IsX01 = true, Won = false }).Profile;
                won = LearningRules.Apply(won, Template, new GameEvidence { IsX01 = true, Won = true }).Profile;
            }

            Assert.Equal(Template.Personality.Confidence, lost.Personality.Confidence);       // −0,5 noch unsichtbar
            Assert.Equal(Template.Personality.Confidence + 2, won.Personality.Confidence);    // +2,0
        }

        [Fact]
        public async Task Learning_WritesHistoryOnce_AndBumpsVersionOnVisibleChange()
        {
            var uow = new FakeUnitOfWork();
            var almost = Template with
            {
                Key = "own-",
                Learning = new BotLearningState { Progress = new Dictionary<string, double> { ["skill.overall"] = 0.8 } }
            };
            var bot = new BotEntity { Id = 42, OwnerUserId = 1, Name = "Mini-Me", BaseBotKey = "scorer", ProfileJson = BotProfileJson.Serialize(almost), ProfileVersion = 3 };
            uow.Bots.GetByIdAsync(42, Arg.Any<CancellationToken>()).Returns(bot);
            var game = new GameEntity { Id = 7 };
            game.Participants.Add(new GameParticipantEntity { Id = BotParticipant, Type = ParticipantTypeEnum.Bot, BotId = 42 });
            game.Participants.Add(new GameParticipantEntity { Id = GuestParticipant, Order = 1, Type = ParticipantTypeEnum.Guest, GuestName = "Gast" });
            BotHistoryEntity? history = null;
            await uow.Bots.AddHistoryAsync(Arg.Do<BotHistoryEntity>(h => history = h), Arg.Any<CancellationToken>());
            var sut = new BotLearning(uow.UnitOfWork, Catalog);

            await sut.LearnFromGameAsync(game, LegWonOnD20());

            Assert.Equal(4, bot.ProfileVersion);
            Assert.Equal(Template.Skill.Overall + 1, BotProfileJson.Deserialize(bot.ProfileJson)!.Skill.Overall);
            Assert.Equal((42L, 7L, 4), (history!.BotId, history.GameId, history.ProfileVersion));
            Assert.Contains("Overall +1", history.Summary);

            // Zweites Spielende (z. B. nach Undo): kein zweites Lernen.
            uow.Bots.HasLearnedFromAsync(42, 7, Arg.Any<CancellationToken>()).Returns(true);
            await sut.LearnFromGameAsync(game, LegWonOnD20());
            Assert.Equal(4, bot.ProfileVersion);
        }
    }
}
