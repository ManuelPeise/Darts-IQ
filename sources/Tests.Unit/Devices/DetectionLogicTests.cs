using Logic.Bots;
using Logic.Devices;
using Logic.Game;
using Logic.Game.Engine;
using Logic.Game.Settings;
using Logic.Game.Stats;
using Shared.Enums;
using Shared.Interfaces.Logic.Bots;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Device;
using Shared.Models.Entities.Game;
using Shared.Models.External.Device;
using Shared.Models.External.Game;
using Shared.Models.Internal.Device;
using Shared.Models.Internal.Game;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Devices
{
    /// <summary>Kamera → Aufnahme → Spielstand, mit echter Spiel-Logik. Tom (Gast) gegen Ben (Gast), 301 Straight Out.</summary>
    public class DetectionLogicTests
    {
        private const long DeviceId = 30;
        private const long SensorId = 70;
        private const long GameId = 300;
        private const long Tom = 40;
        private const long Ben = 41;

        private readonly FakeUnitOfWork _uow = new();
        private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 18, 0, 0, TimeSpan.Zero));
        private readonly GameLogic _games;
        private readonly DetectionLogic _sut;
        private readonly GameEntity _game;
        private readonly InputDeviceEntity _board = new() { Id = DeviceId, Name = "Board", OwnerUserId = 1, TokenHash = "x", ActiveGameId = GameId };
        private Guid _round = Guid.NewGuid();

        public DetectionLogicTests()
        {
            var notifier = Substitute.For<IGameNotifier>();
            var bot = Substitute.For<IBotPlayer>();
            bot.Throw(Arg.Any<Dart>(), Arg.Any<int>()).Returns(Dart.Miss);
            _games = new GameLogic(_uow.UnitOfWork, new ThrowEngine(), bot, Substitute.For<IBotBrain>(), new SystemBotCatalog(),
                Substitute.For<IBotLearning>(), new X01StatsCalculator(), notifier, Substitute.For<IPresenceTracker>(), _time);
            _sut = new DetectionLogic(_uow.UnitOfWork, _games, notifier, _time);

            _uow.InputDevices.GetByIdAsync(DeviceId, Arg.Any<CancellationToken>()).Returns(_board);
            _uow.BoardSensors.GetWithDeviceAsync(SensorId, Arg.Any<CancellationToken>())
                .Returns(new BoardSensorEntity { Id = SensorId, DeviceId = DeviceId, Device = _board, Name = "S24", TokenHash = "y" });
            _game = GivenGame();
        }

        private GameEntity GivenGame(ParticipantTypeEnum second = ParticipantTypeEnum.Guest)
        {
            var game = new GameEntity
            {
                Id = GameId,
                Mode = GameModeEnum.X01,
                SettingsJson = GameSettingsSerializer.Serialize(new X01Settings { StartScore = 301, OutMode = X01OutModeEnum.Straight, LegsToWin = 3 }),
                CreatedByDeviceId = DeviceId,
                InputMode = GameInputModeEnum.Automatic
            };
            game.Participants.Add(new GameParticipantEntity { Id = Tom, Order = 0, Type = ParticipantTypeEnum.Guest, GuestName = "Tom" });
            game.Participants.Add(new GameParticipantEntity { Id = Ben, Order = 1, Type = second, GuestName = "Ben" });
            _uow.Games.GetWithDetailsAsync(GameId, Arg.Any<CancellationToken>()).Returns(game);
            _uow.Games.GetAnnouncementsAsync(GameId, Arg.Any<int>(), Arg.Any<CancellationToken>())
                .Returns(call => game.Announcements.Where(a => a.Sequence > call.Arg<int>()).OrderBy(a => a.Sequence).ToList());
            return game;
        }

        private async Task<DetectionOutcomeEnum> See(string dart, bool estimated = false, long ageMs = 900, Guid? throwId = null)
        {
            var d = Dart.Parse(dart);
            return (await _sut.SubmitAsync(SensorId, new DetectedDartRequest
            {
                ThrowId = throwId ?? Guid.NewGuid(), RoundId = _round, Segment = d.Segment, Multiplier = d.Multiplier,
                IsEstimated = estimated, AgeMs = ageMs, PositionXMm = 1, PositionYMm = 2
            })).Outcome;
        }

        /// <summary>Tom: Rest 101 und wieder am Zug.</summary>
        private const string To101 = "T20 T20 T20 S20 Miss Miss";

        /// <summary>Toms Darts von Hand eingeben; Ben wirft immer daneben. Danach ist Tom am Zug.</summary>
        private async Task TomByHand(string darts)
        {
            async Task Enter(GameStateDto state, Dart dart)
            {
                var result = await _games.ThrowAsync(GameActor.Device(DeviceId), GameId, new ThrowRequest
                {
                    ThrowId = Guid.NewGuid(), ParticipantId = state.CurrentParticipantId!.Value, ExpectedVersion = state.Version, Segment = dart.Segment, Multiplier = dart.Multiplier
                });
                Assert.Equal(ThrowStatusEnum.Accepted, result.Status);
            }

            async Task BenMisses()
            {
                while ((await State()) is { CurrentParticipantId: Ben } state)
                {
                    await Enter(state, Dart.Miss);
                }
            }

            foreach (var dart in darts.Split(' '))
            {
                await BenMisses();
                await Enter(await State(), Dart.Parse(dart));
            }

            await BenMisses();
        }

        private async Task Pull()
        {
            await _sut.EndRoundAsync(SensorId, _round);
            _round = Guid.NewGuid();
        }

        private static VisitDartRequest Field(string dart) => new() { Segment = Dart.Parse(dart).Segment, Multiplier = Dart.Parse(dart).Multiplier };

        private static AddVisitDartRequest Missing(string dart, int? index = null)
            => new() { Segment = Dart.Parse(dart).Segment, Multiplier = Dart.Parse(dart).Multiplier, Index = index };

        private async Task<VisitDto?> Visit() => (await _sut.GetCurrentAsync(DeviceId)).Visit;
        private async Task<GameStateDto> State() => await _games.GetStateAsync(GameActor.Device(DeviceId), GameId);
        private async Task<int?> Rest(long participant) => (await State()).Participants.Single(p => p.Id == participant).Remaining;

        [Fact]
        public async Task ThreeDartsAndPull_CountForPlayerAtTurn_AndConfirm()
        {
            await See("T20");
            await See("S20", estimated: true);
            Assert.Equal(221, await Rest(Tom)); // geschätzte Darts zählen sofort
            await See("S1");
            Assert.True((await Visit())!.CanCorrect);

            await Pull();

            Assert.Null(await Visit());
            Assert.Equal(220, await Rest(Tom));
            var state = await State();
            Assert.Equal((long?)Ben, state.CurrentParticipantId);
            Assert.False(state.CanUndo);
        }

        /// <summary>Zwei Spieler mit Konto am selben Board: Die Kamera zählt für den, der am Zug ist – beide mit eigener Statistik.</summary>
        [Fact]
        public async Task TwoConnectedMembers_CameraCountsForPlayerAtTurn_WithStatsForBoth()
        {
            foreach (var (participant, userId) in _game.Participants.Zip(new long[] { 2, 3 }))
            {
                participant.Type = ParticipantTypeEnum.User;
                participant.GuestName = null;
                participant.UserId = userId;
                participant.User = TestUsers.Create(id: userId);
            }

            var now = _time.GetUtcNow().UtcDateTime;
            _uow.InputDevices.GetActiveSessionsAsync(DeviceId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(
            [
                new InputDeviceSessionEntity { DeviceId = DeviceId, UserId = 2, StartedAt = now, LastActivityAt = now },
                new InputDeviceSessionEntity { DeviceId = DeviceId, UserId = 3, StartedAt = now, LastActivityAt = now }
            ]);
            var stats = new List<PlayerLegStatsEntity>();
            await _uow.PlayerLegStats.AddAsync(Arg.Do<PlayerLegStatsEntity>(stats.Add), Arg.Any<CancellationToken>());
            _uow.PlayerLegStats.GetByGameAsync(GameId, Arg.Any<CancellationToken>()).Returns(_ => stats.ToList());

            async Task Round(params string[] darts)
            {
                foreach (var dart in darts)
                {
                    Assert.Equal(DetectionOutcomeEnum.Counted, await See(dart));
                }

                await Pull();
            }

            await Round("T20", "T20", "T20");
            await Round("S20", "S20", "S20");
            Assert.Equal((121, 241), (await Rest(Tom), await Rest(Ben)));

            await Round("T20", "T20", "S1");

            Assert.Equal(new long[] { 2, 3 }, stats.Select(s => s.UserId).Order());
            Assert.Equal((6, 3), (stats.Single(s => s.UserId == 2).DartsThrown, stats.Single(s => s.UserId == 3).DartsThrown));
            Assert.True(stats.Single(s => s.UserId == 2).Won);
            Assert.False(stats.Single(s => s.UserId == 3).Won);
        }

        private string Said() => string.Join(" | ", _game.Announcements.OrderBy(a => a.Sequence).Select(a => a.Text));

        [Fact]
        public async Task Announcement_OnlyAfterPull_WithCorrectedScore()
        {
            await See("S1", estimated: true);
            await See("T20");
            await See("T20");
            await _sut.CorrectAsync(DeviceId, (await Visit())!.Darts[0].DetectionId, Field("T20"));
            Assert.Equal("", Said());

            await Pull();

            Assert.Equal("One hundred and eighty | Ben, you require 301.", Said());
            Assert.All(_game.Announcements, a => Assert.Equal(GameInputModeEnum.Automatic, a.Speaker));
        }

        [Fact]
        public async Task Announcement_MissingDart_WaitsForAnswer()
        {
            await See("T20");
            await See("S1");
            await Pull();
            Assert.Equal("", Said());

            await _sut.AddAsync(DeviceId, (await Visit())!.VisitId, Missing("S20"));

            Assert.Equal("Eighty-one | Ben, you require 301.", Said());
        }

        [Fact]
        public async Task Announcement_RepeatedPull_SaysNothingNew()
        {
            await See("S1");
            await See("S1");
            await See("S1");
            await _sut.EndRoundAsync(SensorId, _round);
            await _sut.EndRoundAsync(SensorId, _round);

            Assert.Equal("Three | Ben, you require 301.", Said());
        }

        [Fact]
        public async Task ManualGame_IgnoresCamera()
        {
            _game.InputMode = GameInputModeEnum.Manual;

            Assert.Equal(DetectionOutcomeEnum.Ignored, await See("T20"));
            Assert.Equal(0, _game.Darts.Count);
        }

        [Fact]
        public async Task InputMode_OpenVisit_CannotSwitch()
        {
            await See("T20");

            var ex = await Assert.ThrowsAsync<GameException>(() => _games.SetInputModeAsync(GameActor.Device(DeviceId), GameId, GameInputModeEnum.Manual));

            Assert.Equal(GameErrorTypeEnum.VisitOpen, ex.ErrorType);
        }

        [Fact]
        public async Task SameThrowId_CountsOnce()
        {
            var id = Guid.NewGuid();
            await See("T20", throwId: id);
            var again = await See("T20", throwId: id);

            Assert.Equal(DetectionOutcomeEnum.Counted, again);
            Assert.Equal(241, await Rest(Tom));
        }

        [Fact]
        public async Task Retry_AfterConflict_CountsDartAndPull()
        {
            var id = Guid.NewGuid();
            await See("S1");
            await See("S1");
            // Wie nach einem Konflikt: Dart bzw. Ziehen ist gespeichert, aber noch nicht verarbeitet.
            var visit = _uow.BoardVisits.Visits.Single();
            visit.Detections.Add(new DartDetectionEntity { Visit = visit, ThrowId = id, Order = 2, DetectedSegment = 20, DetectedMultiplier = 3, Segment = 20, Multiplier = 3 });

            Assert.Equal(DetectionOutcomeEnum.Counted, await See("T20", throwId: id));
            visit.PulledAt = _time.Now.UtcDateTime;
            await Pull();

            Assert.Equal(BoardVisitStatusEnum.Closed, visit.Status);
            Assert.Equal(239, await Rest(Tom));
        }

        [Fact]
        public async Task Correct_FirstOfThreeDarts_BeforePull_RecalculatesTurn()
        {
            await See("S1", estimated: true);
            await See("T20");
            await See("T20");
            var first = (await Visit())!.Darts[0];
            Assert.True(first.IsEstimated);

            var after = await _sut.CorrectAsync(DeviceId, first.DetectionId, Field("T20"));

            Assert.Equal(121, await Rest(Tom));
            Assert.False(after.Visit!.Darts[0].IsEstimated);
            var detection = _uow.BoardVisits.Visits.Single().Detections.First();
            Assert.Equal((int?)1, detection.DetectedSegment); // Erkennung bleibt als Trainingsdatum erhalten
            Assert.Null(detection.PositionXMm);
            Assert.Contains(_game.Darts, d => d.ThrowId == detection.BookedThrowId && d.RevokedAtVersion == null);
            Assert.Equal(3, _game.Darts.Count(d => d.RevokedAtVersion == null));
        }

        [Fact]
        public async Task Correct_AfterPull_IsLocked()
        {
            await See("S1");
            await See("S1");
            await See("S1");
            var id = (await Visit())!.Darts[0].DetectionId;
            await Pull();

            var ex = await Assert.ThrowsAsync<DeviceException>(() => _sut.CorrectAsync(DeviceId, id, Field("T20")));

            Assert.Equal(DeviceErrorTypeEnum.VisitLocked, ex.ErrorType);
            Assert.Equal(298, await Rest(Tom));
        }

        [Fact]
        public async Task ExtraDart_NeverCountsForOpponent()
        {
            await See("S1");
            await See("S1");
            await See("S1");
            var extra = await See("T20");
            await Pull();

            Assert.Equal(DetectionOutcomeEnum.Extra, extra);
            Assert.Equal(301, await Rest(Ben));
        }

        [Fact]
        public async Task Bust_IsExtraForRest_AndCorrectionReopensTurn()
        {
            await TomByHand(To101);
            await See("T20");
            Assert.Equal(DetectionOutcomeEnum.Counted, await See("T20")); // Bust
            Assert.Equal(DetectionOutcomeEnum.Extra, await See("S5"));
            Assert.Equal(101, await Rest(Tom));

            await _sut.CorrectAsync(DeviceId, (await Visit())!.Darts[1].DetectionId, Field("S20"));

            Assert.Equal(16, await Rest(Tom)); // 60 + 20 + 5, der dritte Dart zählt jetzt
        }

        [Fact]
        public async Task PullWithTwoDarts_AsksForMissing_AndHoldsNextPlayer()
        {
            await See("T20");
            await See("T20");
            await Pull();

            var visit = (await Visit())!;
            Assert.Equal(BoardVisitStatusEnum.AwaitingDarts, visit.Status);
            Assert.Equal(1, visit.MissingDarts);
            Assert.Equal(DetectionOutcomeEnum.Held, await See("S20")); // Ben wirft schon
            Assert.Equal(301, await Rest(Ben));

            await _sut.AddAsync(DeviceId, visit.VisitId, Missing("Miss"));

            Assert.Equal(181, await Rest(Tom));
            Assert.Equal(281, await Rest(Ben));
            Assert.Equal((long?)Ben, (await Visit())!.ParticipantId);
        }

        [Fact]
        public async Task Add_InFront_KeepsThrowingOrder()
        {
            await TomByHand(To101);
            await See("S20");
            await See("S1");
            await Pull();

            await _sut.AddAsync(DeviceId, (await Visit())!.VisitId, Missing("T20", 0));

            var turn = (await State()).Legs.Single().Turns.Last(x => x.ParticipantId == Tom);
            Assert.Equal("T20 S20 S1", string.Join(' ', turn.Darts.Select(d => d.Label)));
            Assert.Null(await Visit());
        }

        [Fact]
        public async Task WinningDart_IsPendingUntilPull()
        {
            for (var leg = 0; leg < 2; leg++)
            {
                await TomByHand("T20 T20 T20 T20 T20 S1");
            }

            await TomByHand(To101);
            await See("T20");
            await See("S20");
            var last = await See("S20"); // 101 - 100 = 1
            Assert.Equal(DetectionOutcomeEnum.Counted, last);
            var id = (await Visit())!.Darts[2].DetectionId;

            await _sut.CorrectAsync(DeviceId, id, new VisitDartRequest { Segment = 7, Multiplier = 3 }); // 21 → Rest 0

            Assert.Equal(DetectionOutcomeEnum.WinPending, (await Visit())!.Darts[2].Outcome);
            Assert.Equal(GameStatusEnum.InProgress, (await State()).Status);

            await Pull();

            var state = await State();
            Assert.Equal(GameStatusEnum.Finished, state.Status);
            Assert.Equal((long?)Tom, state.WinnerParticipantId);
        }

        [Fact]
        public async Task WinningLeg_CountsAtOnce_AndIsCorrectable()
        {
            await TomByHand(To101);
            await See("T20");
            await See("S20");
            Assert.Equal(DetectionOutcomeEnum.Counted, await See("T7")); // Leg, nicht Spiel
            Assert.Equal(2, (await State()).CurrentLegNumber);

            await _sut.CorrectAsync(DeviceId, (await Visit())!.Darts[2].DetectionId, Field("S7"));

            Assert.Equal(1, (await State()).CurrentLegNumber);
            Assert.Equal(14, await Rest(Tom));
        }

        [Fact]
        public async Task AllDartsRemoved_EndsWithoutQuestion()
        {
            await See("S5");
            await _sut.RemoveAsync(DeviceId, (await Visit())!.Darts[0].DetectionId);
            Assert.Equal(301, await Rest(Tom));

            await Pull();

            Assert.Null(await Visit());
            Assert.Equal((long?)Tom, (await State()).CurrentParticipantId);
        }

        [Fact]
        public async Task LateDart_CountsOnlyAfterAdoption()
        {
            await See("S20");
            Assert.Equal(DetectionOutcomeEnum.Late, await See("T20", ageMs: 60_000));
            Assert.Equal(281, await Rest(Tom));

            await _sut.CorrectAsync(DeviceId, (await Visit())!.Darts[1].DetectionId, Field("T20"));

            Assert.Equal(221, await Rest(Tom));
        }

        [Fact]
        public async Task MissedPullMessage_NewRoundConfirmsPrevious()
        {
            await See("S1");
            await See("S1");
            await See("S1");
            _round = Guid.NewGuid(); // „leer“ ging verloren

            await See("T20");

            Assert.Equal(298, await Rest(Tom));
            Assert.Equal(241, await Rest(Ben));
        }

        [Fact]
        public async Task CloseOnBoard_LaterDartsOfSameRound_DoNotCount()
        {
            await See("S1");
            await See("S1");
            await See("S1");
            await _sut.CloseAsync(DeviceId, (await Visit())!.VisitId);

            Assert.Equal(DetectionOutcomeEnum.Extra, await See("T20"));
            Assert.Equal(301, await Rest(Ben));
        }

        [Fact]
        public async Task OpenVisit_BlocksManualInputUndoAndBot()
        {
            await See("S1");
            var device = GameActor.Device(DeviceId);
            var version = new VersionRequest { ExpectedVersion = _game.Version };

            foreach (var action in new Func<Task>[]
                     {
                         () => _games.UndoAsync(device, GameId, version),
                         () => _games.RedoAsync(device, GameId, version),
                         () => _games.BotThrowAsync(device, GameId, version),
                         () => _games.ThrowAsync(device, GameId, new ThrowRequest { ThrowId = Guid.NewGuid(), ParticipantId = Tom, ExpectedVersion = _game.Version, Segment = 1 })
                     })
            {
                var ex = await Assert.ThrowsAsync<GameException>(action);
                Assert.Equal(GameErrorTypeEnum.VisitOpen, ex.ErrorType);
            }
        }

        [Fact]
        public async Task DartsEnteredByHandBefore_StayInTurn()
        {
            await _games.ThrowAsync(GameActor.Device(DeviceId), GameId, new ThrowRequest { ThrowId = Guid.NewGuid(), ParticipantId = Tom, Segment = 20, Multiplier = 3 });

            await See("S1");
            Assert.Equal(1, (await Visit())!.MissingDarts);
            await See("S1");
            Assert.Equal(DetectionOutcomeEnum.Extra, await See("S1"));
            Assert.Equal(239, await Rest(Tom));
        }

        [Fact]
        public async Task WithoutActiveGame_IsIgnored()
        {
            _board.ActiveGameId = null;

            Assert.Equal(DetectionOutcomeEnum.Ignored, await See("T20"));
            Assert.Equal(0, _game.Darts.Count);
        }

        [Fact]
        public async Task BotAtTurn_HoldsDarts()
        {
            var game = GivenGame(ParticipantTypeEnum.Bot);
            game.StartingParticipantIndex = 1;

            Assert.Equal(DetectionOutcomeEnum.Held, await See("T20"));
            Assert.Equal(0, game.Darts.Count);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task BotFinished_CountsDartsThrownMeanwhile(bool pulled)
        {
            var game = GivenGame(ParticipantTypeEnum.Bot);
            game.StartingParticipantIndex = 1;
            await See("T20");
            await See("T20");
            await See("T20");
            if (pulled)
            {
                await Pull();
            }

            // Der Bot wirft seine Aufnahme zu Ende.
            for (var i = 0; i < 3; i++)
            {
                var response = await _games.BotThrowAsync(GameActor.Device(DeviceId), GameId, new VersionRequest { ExpectedVersion = game.Version });
                Assert.Equal(ThrowStatusEnum.Accepted, response.Status);
            }

            await _sut.ResumeAsync(DeviceId);

            Assert.Equal(121, await Rest(Tom));
            Assert.Equal(pulled, await Visit() == null); // ungezogen bleibt die Aufnahme korrigierbar
        }

        [Fact]
        public async Task MovedDart_KeepsNewPosition_FieldChangeWithoutPositionDropsIt()
        {
            await See("S1", estimated: true);
            var id = (await Visit())!.Darts[0].DetectionId;
            Assert.Equal(1d, (await Visit())!.Darts[0].PositionXMm);

            await _sut.CorrectAsync(DeviceId, id, new VisitDartRequest { Segment = 20, Multiplier = 3, PositionXMm = 2, PositionYMm = 103 });
            var moved = (await Visit())!.Darts[0];
            await _sut.CorrectAsync(DeviceId, id, Field("S5"));
            var chosen = (await Visit())!.Darts[0];

            Assert.Equal(("T20", false, 2d, 103d), (moved.Label, moved.IsEstimated, moved.PositionXMm!.Value, moved.PositionYMm!.Value));
            Assert.Null(chosen.PositionXMm);
        }

        [Fact]
        public async Task SwitchingGame_DiscardsOpenVisit()
        {
            await See("S1");

            var current = await _sut.SetActiveGameAsync(DeviceId, null);

            Assert.Null(current.Visit);
            Assert.Null(current.ActiveGameId);
            Assert.True((await State()).CanUndo); // nicht bestätigt, normal zurücknehmbar
        }

        [Fact]
        public async Task InvalidField_IsRejected()
        {
            var ex = await Assert.ThrowsAsync<DeviceException>(() => _sut.SubmitAsync(SensorId,
                new DetectedDartRequest { ThrowId = Guid.NewGuid(), RoundId = _round, Segment = 25, Multiplier = 3 }));

            Assert.Equal(DeviceErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }

        [Fact]
        public async Task OtherBoard_CannotCorrect()
        {
            await See("S1");
            var id = (await Visit())!.Darts[0].DetectionId;
            _uow.InputDevices.GetByIdAsync(99, Arg.Any<CancellationToken>()).Returns(new InputDeviceEntity { Id = 99, Name = "Fremd", TokenHash = "z" });

            var ex = await Assert.ThrowsAsync<DeviceException>(() => _sut.CorrectAsync(99, id, Field("T20")));

            Assert.Equal(DeviceErrorTypeEnum.DeviceNotFound, ex.ErrorType);
        }

        // ------------------------------------------------------------------ Prüfung nach dem Ziehen

        private async Task<CurrentVisitDto> ConfirmAll() => await _sut.ConfirmAsync(DeviceId, (await Visit())!.VisitId);

        [Fact]
        public async Task ReviewAll_PullWaitsForConfirm_AndHoldsNextPlayer()
        {
            _game.DetectionReview = DetectionReviewEnum.All;
            await See("T20");
            await See("T20");
            await See("S1");
            await Pull();

            var visit = (await Visit())!;
            Assert.Equal(BoardVisitStatusEnum.AwaitingReview, visit.Status);
            Assert.True(visit.CanCorrect);
            Assert.All(visit.Darts, d => Assert.True(d.NeedsReview));
            Assert.Equal(180, await Rest(Tom)); // zählt vorläufig
            Assert.Equal("", Said()); // angesagt wird erst nach der Prüfung
            Assert.Equal(DetectionOutcomeEnum.Held, await See("S20")); // Ben wirft schon

            await ConfirmAll();

            Assert.EndsWith("Ben, you require 301.", Said());
            Assert.Equal(281, await Rest(Ben));
            Assert.Equal((long?)Ben, (await Visit())!.ParticipantId);
        }

        [Fact]
        public async Task ReviewAll_CorrectAfterPull_ThenConfirm()
        {
            _game.DetectionReview = DetectionReviewEnum.All;
            await See("S1");
            await See("S1");
            await See("S1");
            await Pull();

            var current = await _sut.CorrectAsync(DeviceId, (await Visit())!.Darts[0].DetectionId, Field("T20"));

            Assert.Equal(BoardVisitStatusEnum.AwaitingReview, current.Visit!.Status); // zwei Darts noch ungeprüft
            Assert.Equal(new[] { false, true, true }, current.Visit.Darts.Select(d => d.NeedsReview));
            Assert.Equal(239, await Rest(Tom));

            await ConfirmAll();

            Assert.Null(await Visit());
            Assert.Equal(239, await Rest(Tom));
            Assert.False((await State()).CanUndo);
            await Assert.ThrowsAsync<DeviceException>(() => _sut.CorrectAsync(DeviceId, current.Visit.Darts[1].DetectionId, Field("T20")));
        }

        [Fact]
        public async Task ReviewEstimated_AsksOnlyForEstimated()
        {
            _game.DetectionReview = DetectionReviewEnum.Estimated;
            await See("T20");
            await See("S20", estimated: true);
            await See("S1");
            await Pull();

            var visit = (await Visit())!;
            Assert.Equal(BoardVisitStatusEnum.AwaitingReview, visit.Status);
            Assert.Equal(new[] { false, true, false }, visit.Darts.Select(d => d.NeedsReview));

            await _sut.CorrectAsync(DeviceId, visit.Darts[1].DetectionId, Field("S20")); // „S20 stimmt“

            Assert.Null(await Visit());
            Assert.Equal(220, await Rest(Tom));
        }

        [Fact]
        public async Task ReviewEstimated_WithoutEstimated_PullConfirms()
        {
            _game.DetectionReview = DetectionReviewEnum.Estimated;
            await See("T20");
            await See("T20");
            await See("T20");
            await Pull();

            Assert.Null(await Visit());
            Assert.Equal(121, await Rest(Tom));
        }

        [Fact]
        public async Task ReviewAll_ConfirmBeforePull_PullConfirms()
        {
            _game.DetectionReview = DetectionReviewEnum.All;
            await See("T20");
            await See("T20");
            await See("T20");
            await ConfirmAll();
            await Pull();

            Assert.Null(await Visit());
            Assert.Equal(121, await Rest(Tom));
        }

        [Fact]
        public async Task ReviewAll_DartAfterConfirm_StillNeedsReview()
        {
            _game.DetectionReview = DetectionReviewEnum.All;
            await See("T20");
            await ConfirmAll();
            await See("S1");
            await Pull();

            var visit = (await Visit())!;
            Assert.Equal(BoardVisitStatusEnum.AwaitingReview, visit.Status);
            Assert.Equal(new[] { false, true }, visit.Darts.Select(d => d.NeedsReview));
        }

        [Fact]
        public async Task ReviewAll_TwoDarts_ReviewFirst_ThenAskForMissing()
        {
            _game.DetectionReview = DetectionReviewEnum.All;
            await See("T20");
            await See("T20");
            await Pull();
            Assert.Equal(BoardVisitStatusEnum.AwaitingReview, (await Visit())!.Status);

            var current = await ConfirmAll();

            Assert.Equal(BoardVisitStatusEnum.AwaitingDarts, current.Visit!.Status);
            Assert.Equal(1, current.Visit.MissingDarts);
        }

        [Fact]
        public async Task Confirm_AfterBooking_IsLocked()
        {
            _game.DetectionReview = DetectionReviewEnum.All;
            await See("T20");
            await See("T20");
            await Pull();
            var visitId = (await Visit())!.VisitId;
            await ConfirmAll();

            var ex = await Assert.ThrowsAsync<DeviceException>(() => _sut.ConfirmAsync(DeviceId, visitId));

            Assert.Equal(DeviceErrorTypeEnum.VisitLocked, ex.ErrorType);
        }
    }
}
