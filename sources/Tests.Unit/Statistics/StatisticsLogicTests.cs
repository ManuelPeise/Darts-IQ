using Logic.Game;
using Logic.Game.Engine;
using Logic.Game.Settings;
using Logic.Statistics;
using Shared.Enums;
using Shared.Interfaces.Logic.Administration;
using Shared.Models.Entities.Game;
using Shared.Models.External.Statistics;
using Shared.Models.Internal.Game;
using Shared.Models.Internal.Profile;
using Shared.Models.Internal.Statistics;
using Tests.Unit.Game;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Statistics
{
    public class StatisticsLogicTests
    {
        private const long UserId = 5;
        private const long OtherUserId = 9;

        private readonly FakeUnitOfWork _uow = new();
        private readonly IProfileAccessChecker _access = Substitute.For<IProfileAccessChecker>();
        private readonly StatisticsLogic _sut;
        private readonly List<GameEntity> _games = [];

        public StatisticsLogicTests()
        {
            _sut = new StatisticsLogic(_uow.UnitOfWork, new GameStateProvider(new ThrowEngine()), _access);
            _access.CanSeeFieldAsync(Arg.Any<long>(), Arg.Any<long?>(), ProfileFieldEnum.Statistics, Arg.Any<CancellationToken>()).Returns(true);
            _uow.Statistics.GetGamesAsync(UserId, Arg.Any<StatisticsFilter>(), Arg.Any<CancellationToken>()).Returns(_ => _games.ToList());
            _uow.Statistics.GetDartPositionsAsync(UserId, Arg.Any<CancellationToken>()).Returns([]);
        }

        /// <summary>Speichert das mit dem GameDriver gespielte Spiel als Entity. Alice (Id 1) = Benutzer, übrige = Gäste.</summary>
        private GameEntity Store(GameDriver driver, long id = 1, DateTime? createdAt = null)
        {
            var game = new GameEntity
            {
                Id = id,
                Mode = driver.Setup.Settings.Mode,
                SettingsJson = GameSettingsSerializer.Serialize(driver.Setup.Settings),
                StartingParticipantIndex = driver.Setup.StartingParticipantIndex,
                Version = driver.Log.Version,
                CreatedAt = createdAt ?? new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc),
                Status = driver.State.IsFinished ? GameStatusEnum.Finished : GameStatusEnum.InProgress,
                WinnerParticipantId = driver.State.WinnerParticipantId
            };

            for (var i = 0; i < driver.Setup.Participants.Count; i++)
            {
                var p = driver.Setup.Participants[i];
                game.Participants.Add(i == 0
                    ? new GameParticipantEntity { Id = p.Id, Order = i, Type = ParticipantTypeEnum.User, UserId = UserId }
                    : new GameParticipantEntity { Id = p.Id, Order = i, Type = ParticipantTypeEnum.Guest, GuestName = p.Name });
            }

            foreach (var d in driver.Log.Darts)
            {
                game.Darts.Add(new GameDartEntity
                {
                    GameId = id, ThrowId = d.ThrowId, Sequence = d.Sequence, ParticipantId = d.ParticipantId,
                    Segment = d.Dart.Segment, Multiplier = d.Dart.Multiplier, StartsTurn = d.StartsTurn, RevokedAtVersion = d.RevokedAtVersion
                });
            }

            _games.Add(game);
            return game;
        }

        private static PlayerLegStatsEntity Row(GameEntity game, int leg, bool won, int darts, int points, int f9Darts, int f9Points,
            int attempts, int hits, int? checkout = null, int c180 = 0)
        {
            game.SettingsJson ??= GameSettingsSerializer.Serialize(new X01Settings { StartScore = 501, OutMode = X01OutModeEnum.Double, LegsToWin = 3 });
            return new()
            {
                Game = game, GameId = game.Id, ParticipantId = 1, UserId = UserId, LegNumber = leg, Won = won,
                DartsThrown = darts, PointsScored = points, First9Darts = f9Darts, First9Points = f9Points,
                CheckoutAttempts = attempts, CheckoutHits = hits, CheckoutScore = checkout, Count180 = c180
            };
        }

        // ---------------- Zugriff

        [Fact]
        public async Task OtherUser_WithoutPermission_IsNotFound()
        {
            _access.CanSeeFieldAsync(UserId, OtherUserId, ProfileFieldEnum.Statistics, Arg.Any<CancellationToken>()).Returns(false);

            var ex = await Assert.ThrowsAsync<ProfileException>(() => _sut.GetX01SummaryAsync(OtherUserId, UserId, new StatisticsQuery()));

            Assert.Equal(ProfileErrorTypeEnum.ProfileNotFound, ex.ErrorType);
            await _uow.Statistics.DidNotReceiveWithAnyArgs().GetX01LegStatsAsync(default, default!, default);
        }

        [Fact]
        public async Task Filter_IsPassedToRepository()
        {
            var from = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            await _sut.GetHeatmapAsync(UserId, UserId, new StatisticsQuery { From = from, Mode = GameModeEnum.Cricket, ExcludeBotGames = true });

            await _uow.Statistics.Received(1).GetGamesAsync(UserId,
                Arg.Is<StatisticsFilter>(f => f.From == from && f.Mode == GameModeEnum.Cricket && f.ExcludeBotGames),
                Arg.Any<CancellationToken>());
        }

        // ---------------- X01 Übersicht & Verlauf

        [Fact]
        public void Summary_AggregatesLegStats()
        {
            var game = new GameEntity { Id = 1, Status = GameStatusEnum.Finished, WinnerParticipantId = 1 };
            var rows = new List<PlayerLegStatsEntity>
            {
                Row(game, 1, won: true, darts: 15, points: 501, f9Darts: 9, f9Points: 300, attempts: 2, hits: 1, checkout: 40, c180: 1),
                Row(game, 2, won: false, darts: 18, points: 400, f9Darts: 9, f9Points: 240, attempts: 3, hits: 0)
            };

            var dto = StatisticsLogic.BuildSummary(UserId, rows, _ => true);

            Assert.Equal((1, 1, 2, 1), (dto.MatchesPlayed, dto.MatchesWon, dto.LegsPlayed, dto.LegsWon));
            Assert.Equal(81.91m, dto.ThreeDartAverage);      // 901 * 3 / 33
            Assert.Equal(90m, dto.First9Average);            // 540 * 3 / 18
            Assert.Equal(20m, dto.CheckoutRate);             // 1 / 5
            Assert.Equal(40, dto.HighestFinish);
            Assert.Equal(15, dto.BestLegDarts);
            Assert.Equal(100.2m, dto.BestLegAverage);        // 501 * 3 / 15
            Assert.Equal(1, dto.Count180);
        }

        [Fact]
        public void Summary_Empty_IsZero()
        {
            var dto = StatisticsLogic.BuildSummary(UserId, [], _ => true);

            Assert.Equal(0, dto.LegsPlayed);
            Assert.Equal(0m, dto.ThreeDartAverage);
            Assert.Null(dto.HighestFinish);
            Assert.Null(dto.BestLegAverage);
        }

        [Fact]
        public async Task Trend_GroupsByWeek_StartingMonday()
        {
            var monday = new GameEntity { Id = 1, CreatedAt = new DateTime(2026, 11, 30, 20, 0, 0, DateTimeKind.Utc) };   // Mo
            var sunday = new GameEntity { Id = 2, CreatedAt = new DateTime(2026, 12, 6, 20, 0, 0, DateTimeKind.Utc) };    // So, gleiche Woche
            var nextWeek = new GameEntity { Id = 3, CreatedAt = new DateTime(2026, 12, 8, 20, 0, 0, DateTimeKind.Utc) };  // Di, nächste Woche
            _uow.Statistics.GetX01LegStatsAsync(UserId, Arg.Any<StatisticsFilter>(), Arg.Any<CancellationToken>()).Returns(new List<PlayerLegStatsEntity>
            {
                Row(monday, 1, true, 15, 501, 9, 300, 1, 1),
                Row(sunday, 1, false, 21, 400, 9, 200, 2, 0),
                Row(nextWeek, 1, true, 18, 501, 9, 270, 1, 1)
            });

            var trend = await _sut.GetX01TrendAsync(UserId, UserId, new TrendQuery { Period = StatisticsPeriodEnum.Week });

            Assert.Equal(2, trend.Count);
            Assert.Equal(new DateTime(2026, 11, 30), trend[0].PeriodStart);
            Assert.Equal(2, trend[0].Legs);
            Assert.Equal(75.08m, trend[0].ThreeDartAverage);  // 901 * 3 / 36
            Assert.Equal(new DateTime(2026, 12, 7), trend[1].PeriodStart);
        }

        [Fact]
        public async Task Overview_SplitsTrainingAndMatch()
        {
            var match = new GameEntity { Id = 1, Kind = GameKindEnum.Match, Status = GameStatusEnum.Finished, WinnerParticipantId = 1 };
            var training = new GameEntity { Id = 2, Kind = GameKindEnum.Training, Status = GameStatusEnum.Finished, WinnerParticipantId = 1 };
            _uow.Statistics.GetX01LegStatsAsync(UserId, Arg.Is<StatisticsFilter>(f => f.Kind == null), Arg.Any<CancellationToken>()).Returns(new List<PlayerLegStatsEntity>
            {
                Row(match, 1, true, 15, 501, 9, 300, 2, 1),
                Row(training, 1, true, 30, 501, 9, 180, 4, 1)
            });

            // Der Bereich im Filter darf die Aufteilung nicht einschränken
            var overview = await _sut.GetX01OverviewAsync(UserId, UserId, new StatisticsQuery { Kind = GameKindEnum.Match });

            Assert.Equal((2, 1, 1), (overview.Total.LegsPlayed, overview.Training.LegsPlayed, overview.Match.LegsPlayed));
            Assert.Equal((66.8m, 50.1m, 100.2m), (overview.Total.ThreeDartAverage, overview.Training.ThreeDartAverage, overview.Match.ThreeDartAverage));
            Assert.Equal((80m, 60m, 100m), (overview.Total.First9Average, overview.Training.First9Average, overview.Match.First9Average));
            Assert.Equal((33.3m, 25m, 50m), (overview.Total.CheckoutRate, overview.Training.CheckoutRate, overview.Match.CheckoutRate));
        }

        [Fact]
        public void Summary_RecentAverage_UsesLastTenLegs()
        {
            List<PlayerLegStatsEntity> Rows(int count) => Enumerable.Range(1, count)
                .Select(i => Row(new GameEntity { Id = i, CreatedAt = new DateTime(2026, 12, 1).AddDays(i) }, 1, true, 15, i == 1 ? 150 : 300, 9, 100, 1, 1))
                .ToList();

            Assert.Null(StatisticsLogic.BuildSummary(UserId, Rows(10), _ => true).RecentAverage);
            Assert.Equal((decimal?)60m, StatisticsLogic.BuildSummary(UserId, Rows(11), _ => true).RecentAverage); // das schwache erste Leg zählt nicht mehr
        }

        [Fact]
        public async Task Details_EvaluateVisitsOfFinishedLegs()
        {
            var game = GameDriver.X01(startScore: 301);
            game.Throws("T20 T20 T20");      // Alice 121
            game.Throws("Miss Miss Miss");
            game.Throws("T20 S1 S20");       // Rest 121: Chance, bleibt 40
            game.Throws("Miss Miss Miss");
            game.Throws("S20 S20");          // Rest 40: Chance, Bust (kein Double)
            game.Throws("Miss Miss Miss");
            game.Throws("D20");              // Rest 40: getroffen
            game.Throws("T20 T20 T20");      // zweites Leg (Gast beginnt), nicht abgeschlossen: zählt nicht
            game.Throws("T20 T20 T20");
            Store(game);

            var details = await _sut.GetX01DetailsAsync(UserId, UserId, new StatisticsQuery());

            Assert.Equal((4, 1, 25m), (details.Visits, details.Busts, details.BustRate));
            Assert.Equal(new[] { 0, 1, 1, 0, 0, 1 }, details.Scores.Select(s => s.Count));            // 40, 81, 180
            Assert.Equal(new[] { 53.3m, 30.5m, 40m }, details.DartAverages);                           // (60+60+40)/3, (60+1)/2, (60+20)/2
            Assert.Equal(new[] { (2, 1), (0, 0), (0, 0), (1, 0) }, details.Checkouts.Select(c => (c.Chances, c.Hits)));
            Assert.Equal((1, 1, 0, 0), (details.LegsStarted, details.LegsStartedWon, details.LegsReceived, details.LegsReceivedWon));
        }

        [Fact]
        public async Task Details_WithoutGames_IsEmpty()
        {
            var details = await _sut.GetX01DetailsAsync(UserId, UserId, new StatisticsQuery());

            Assert.Equal((0, 0m), (details.Visits, details.BustRate));
            Assert.All(details.Scores, s => Assert.Equal(0, s.Count));
        }

        // ---------------- Checkout

        [Fact]
        public async Task CheckoutRate_IgnoresStraightOut()
        {
            var doubleOut = new GameEntity { Id = 1 };
            var straightOut = new GameEntity
            {
                Id = 2, SettingsJson = GameSettingsSerializer.Serialize(new X01Settings { StartScore = 501, OutMode = X01OutModeEnum.Straight, LegsToWin = 3 })
            };
            _uow.Statistics.GetX01LegStatsAsync(UserId, Arg.Any<StatisticsFilter>(), Arg.Any<CancellationToken>()).Returns(new List<PlayerLegStatsEntity>
            {
                Row(doubleOut, 1, true, 15, 501, 9, 300, 4, 1),
                Row(straightOut, 1, true, 15, 501, 9, 300, 1, 1)
            });

            var overview = await _sut.GetX01OverviewAsync(UserId, UserId, new StatisticsQuery());
            var trend = await _sut.GetX01TrendAsync(UserId, UserId, new TrendQuery());

            Assert.Equal((2, 4, 1, 25m), (overview.Total.LegsPlayed, overview.Total.CheckoutAttempts, overview.Total.CheckoutHits, overview.Total.CheckoutRate));
            Assert.Equal(25m, Assert.Single(trend).CheckoutRate);
        }

        [Fact]
        public async Task Checkout_SplitsMissesDartsAndPressure()
        {
            var game = GameDriver.X01(startScore: 301);
            game.Throws("T20 T20 T20");      // Alice 121
            game.Throws("Miss Miss Miss");   // Gast 301
            game.Throws("T20 S1 S20");       // Alice 40
            game.Throws("T20 T20 T20");      // Gast 121: steht auf einem Finish
            game.Throws("Miss S5 S3");       // unter Druck: D20 außen, D20 anderes Feld, 35 ungerade; Rest 32
            game.Throws("Miss Miss Miss");
            game.Throws("S16 D8");           // D16 innen, D8 getroffen
            Store(game);

            var stats = await _sut.GetCheckoutAsync(UserId, UserId, new StatisticsQuery());

            Assert.Equal((4, 1, 25m), (stats.Total.Attempts, stats.Total.Hits, stats.Total.HitRate));
            Assert.Equal(new[] { (2, 0), (2, 1), (0, 0) }, stats.ByDart.Select(d => (d.Attempts, d.Hits)));
            Assert.Equal((4, 0), (stats.UnderPressure.Attempts, stats.WithoutPressure.Attempts));
            Assert.Equal((0, 0), (stats.LegsLost, stats.LegsLostWithChance));
            Assert.Equal(new[] { "D20", "D8", "D16" }, stats.Doubles.Select(d => d.Label));
            Assert.Equal((0, 1, 1), (stats.Doubles[0].MissedInside, stats.Doubles[0].MissedOutside, stats.Doubles[0].MissedOther));
            Assert.Equal((1, 0, 0), (stats.Doubles[2].MissedInside, stats.Doubles[2].MissedOutside, stats.Doubles[2].MissedOther));
            Assert.Null(stats.Doubles[0].Deviation);
        }

        [Fact]
        public async Task Checkout_CountsLostLegsWithChance()
        {
            var game = GameDriver.X01(startScore: 301);
            game.Throws("T20 T20 T20");      // Alice 121
            game.Throws("T20 T20 T20");      // Gast 121
            game.Throws("T20 S1 S20");       // Alice 40
            game.Throws("T20 S1 S20");       // Gast 40
            game.Throws("Miss Miss Miss");   // drei Versuche vergeben
            game.Throws("D20");              // Gast gewinnt
            Store(game);

            var stats = await _sut.GetCheckoutAsync(UserId, UserId, new StatisticsQuery());

            Assert.Equal((1, 1), (stats.LegsLost, stats.LegsLostWithChance));
            Assert.Equal((3, 3), (stats.Total.Attempts, stats.UnderPressure.Attempts));
        }

        [Fact]
        public async Task Checkout_ReturnsPositionsOfAttempts()
        {
            var entity = Store(PlayX01CheckoutGame());
            var hit = entity.Darts.Single(d => d is { Segment: 10, Multiplier: 2 });
            var scoring = entity.Darts.First(d => d is { Segment: 20, Multiplier: 3 });
            _uow.Statistics.GetDartPositionsAsync(UserId, Arg.Any<CancellationToken>())
                .Returns([new DartPosition(hit.ThrowId, 157.96, -51.3), new DartPosition(scoring.ThrowId, 0, 103)]);

            var stats = await _sut.GetCheckoutAsync(UserId, UserId, new StatisticsQuery());

            var point = Assert.Single(stats.Doubles.Single(d => d.Label == "D10").Points);
            Assert.Equal((158.0, -51.3, true), (point.X, point.Y, point.IsHit));
            Assert.Empty(stats.Doubles.Single(d => d.Label == "D20").Points);
        }

        [Fact]
        public void Deviation_IsRelativeToDouble()
        {
            static DartPosition At(double x, double y) => new(Guid.NewGuid(), x, y);

            // D6 liegt rechts: außen = größeres x, im Uhrzeigersinn = nach unten. Der Ausreißer zählt nicht.
            var d6 = DoubleGeometry.Deviation(Dart.D(6), [At(174, -3), At(174, -3), At(176, -5), At(172, -1), At(174, -3), At(0, 100)]);

            Assert.Equal((5, 8.0, 3.0), (d6!.Darts, d6.OutwardMm, d6.ClockwiseMm));
            Assert.Null(DoubleGeometry.Deviation(Dart.D(6), [At(174, 0)]));
            Assert.Null(DoubleGeometry.Deviation(Dart.Bullseye, Enumerable.Repeat(At(1, 1), 9).ToList()));
        }

        // ---------------- Doppelquoten & Heatmap

        private GameDriver PlayX01CheckoutGame()
        {
            var game = GameDriver.X01(startScore: 301);
            game.Throws("T20 T20 T20");      // Alice 121
            game.Throws("Miss Miss Miss");   // Gast
            game.Throws("T20 S1 S20");       // 61 -> 60 -> 40
            game.Throws("Miss Miss Miss");
            game.Throws("S20 D10");          // Versuch D20 (verfehlt), dann D10 getroffen
            return game;
        }

        [Fact]
        public async Task Doubles_CountAttemptsAndHitsPerDouble()
        {
            Store(PlayX01CheckoutGame());

            var doubles = await _sut.GetDoublesAsync(UserId, UserId, new StatisticsQuery());

            var d20 = doubles.Single(d => d.Double == "D20");
            var d10 = doubles.Single(d => d.Double == "D10");
            Assert.Equal((1, 0, 0m), (d20.Attempts, d20.Hits, d20.HitRate));
            Assert.Equal((1, 1, 100m), (d10.Attempts, d10.Hits, d10.HitRate));
            Assert.Equal(2, doubles.Count);
        }

        [Fact]
        public async Task Doubles_IgnoreStraightOutGames()
        {
            var game = GameDriver.X01(startScore: 301, outMode: X01OutModeEnum.Straight);
            game.Throws("T20 T20 T20 Miss Miss Miss T20 T20 S1");
            Store(game);

            Assert.Empty(await _sut.GetDoublesAsync(UserId, UserId, new StatisticsQuery()));
        }

        [Fact]
        public async Task Heatmap_CountsOnlyUsersValidDarts()
        {
            var entity = Store(PlayX01CheckoutGame());
            // Einen Dart des Benutzers nachträglich als zurückgenommen markieren -> darf nicht zählen.
            entity.Darts.Add(new GameDartEntity { GameId = 1, Sequence = 99, ParticipantId = 1, Segment = 5, Multiplier = 1, RevokedAtVersion = 50 });

            var heatmap = await _sut.GetHeatmapAsync(UserId, UserId, new StatisticsQuery());

            Assert.Equal(8, heatmap.TotalDarts);              // nur Alice, ohne Gast und ohne zurückgenommenen Dart
            Assert.Equal(0, heatmap.Misses);
            var t20 = heatmap.Cells[0];
            Assert.Equal(("T20", 4, 50m), (t20.Label, t20.Count, t20.Percent));
            Assert.DoesNotContain(heatmap.Cells, c => c.Label == "S5");
        }

        [Fact]
        public async Task Heatmap_ReturnsPositionsOfCountedDartsOnly()
        {
            var entity = Store(PlayX01CheckoutGame());
            var t20 = entity.Darts.First(d => d is { Segment: 20, Multiplier: 3 });
            _uow.Statistics.GetDartPositionsAsync(UserId, Arg.Any<CancellationToken>())
                .Returns([new DartPosition(t20.ThrowId, 1.26, 103.04), new DartPosition(Guid.NewGuid(), 5, 5)]);

            var heatmap = await _sut.GetHeatmapAsync(UserId, UserId, new StatisticsQuery());

            var point = Assert.Single(heatmap.Points); // der andere gehört zu keinem gezählten Dart
            Assert.Equal((1.3, 103.0), (point.X, point.Y));
            Assert.Equal((4, 3), (heatmap.Cells[0].Count, heatmap.Cells[0].WithoutPosition));
        }

        // ---------------- Training & Cricket

        [Fact]
        public async Task Training_AggregatesAllModes()
        {
            var bobs = new GameDriver(new Bobs27Settings(), players: 1);
            for (var d = 1; d <= 20; d++)
            {
                bobs.Throws($"D{d} Miss Miss");
            }

            bobs.Throws("Bull Miss Miss");
            Store(bobs, id: 1);

            var segment = new GameDriver(new SegmentTrainingSettings { Target = Dart.D(16), DartCount = 6 }, players: 1);
            segment.Throws("D16 Miss Miss D16 S16 Miss");
            Store(segment, id: 2);

            var clock = new GameDriver(new AroundTheClockSettings(), players: 1);
            clock.Throws(string.Join(" ", Enumerable.Range(1, 20).Select(i => $"S{i}")) + " Miss 25");
            Store(clock, id: 3);

            var cricket = new GameDriver(new CricketSettings());
            cricket.Throws("T20 T19 T18");
            cricket.Throws("Miss Miss Miss");
            cricket.Throws("T17 T16 T15");
            cricket.Throws("Miss Miss Miss");
            cricket.Throws("Bull Bull");
            Store(cricket, id: 4);

            var stats = await _sut.GetTrainingAsync(UserId, UserId, new StatisticsQuery());

            Assert.Equal((1, 497, 1), (stats.Bobs27.Games, stats.Bobs27.BestScore!.Value, stats.Bobs27.Completed));

            var d16 = Assert.Single(stats.SegmentTraining);
            Assert.Equal(("D16", 6, 2), (d16.Target, d16.Darts, d16.Hits));
            Assert.Equal(33.3m, d16.HitRate);

            Assert.Equal((1, 1, 22), (stats.AroundTheClock.Games, stats.AroundTheClock.Completed, stats.AroundTheClock.BestDarts!.Value));

            Assert.Equal((1, 1), (stats.Cricket.LegsPlayed, stats.Cricket.LegsWon));
            Assert.Equal(8.25m, stats.Cricket.MarksPerRound);   // 22 Marks in 8 Darts
        }

        [Fact]
        public async Task Training_UnfinishedSessions_AreIgnored()
        {
            var segment = new GameDriver(new SegmentTrainingSettings { Target = Dart.T(20), DartCount = 30 }, players: 1);
            segment.Throws("T20 T20 Miss");
            Store(segment);

            var stats = await _sut.GetTrainingAsync(UserId, UserId, new StatisticsQuery());

            Assert.Empty(stats.SegmentTraining);
        }

        [Theory]
        [InlineData(2, 2, "D1")]
        [InlineData(40, 40, "D20")]
        [InlineData(50, 50, "Bull")]
        public void FinishingDouble_IsDetected(int remaining, int score, string label)
        {
            Assert.True(StatisticsLogic.TryGetFinishingDouble(remaining, out var target));
            Assert.Equal((score, label), (target.Score, target.ToString()));
        }

        [Theory]
        [InlineData(41)]
        [InlineData(1)]
        [InlineData(42)]
        public void FinishingDouble_NotPossible(int remaining)
            => Assert.False(StatisticsLogic.TryGetFinishingDouble(remaining, out _));
    }
}
