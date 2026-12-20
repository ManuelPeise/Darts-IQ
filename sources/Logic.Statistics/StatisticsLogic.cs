using Logic.Shared;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Administration;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Logic.Statistics;
using Shared.Models.Entities.Game;
using Shared.Models.External.Statistics;
using Shared.Models.Internal.Game;
using Shared.Models.Internal.Profile;
using Shared.Models.Internal.Statistics;

namespace Logic.Statistics
{
    /// <summary>
    /// Spielstatistiken. X01-Übersicht und -Verlauf aus <c>player_leg_stats</c> (schnell),
    /// Doppelquoten, Heatmap und Trainingsmodi aus den gespeicherten Darts (über den berechneten Spielstand).
    /// Gezählt werden nur gültige (nicht zurückgenommene) Darts des Benutzers als registrierter Spieler.
    /// </summary>
    public class StatisticsLogic : ALogicBase, IStatisticsLogic
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IGameStateProvider _gameStateProvider;
        private readonly IProfileAccessChecker _accessChecker;

        public StatisticsLogic(IUnitOfWork unitOfWork, IGameStateProvider gameStateProvider, IProfileAccessChecker accessChecker)
        {
            _unitOfWork = unitOfWork;
            _gameStateProvider = gameStateProvider;
            _accessChecker = accessChecker;
        }

        // ------------------------------------------------------------------ X01 Übersicht & Verlauf

        public async Task<X01SummaryDto> GetX01SummaryAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default)
        {
            await EnsureAccessAsync(viewerUserId, userId, ct);
            var rows = await _unitOfWork.Statistics.GetX01LegStatsAsync(userId, Filter(query, null), ct);
            return BuildSummary(userId, rows);
        }

        public async Task<IReadOnlyList<TrendPointDto>> GetX01TrendAsync(long viewerUserId, long userId, TrendQuery query, CancellationToken ct = default)
        {
            await EnsureAccessAsync(viewerUserId, userId, ct);
            var rows = await _unitOfWork.Statistics.GetX01LegStatsAsync(userId, Filter(query, null), ct);

            return rows
                .GroupBy(r => PeriodStart(r.Game.CreatedAt, query.Period))
                .OrderBy(g => g.Key)
                .Select(g => new TrendPointDto
                {
                    PeriodStart = g.Key,
                    Legs = g.Count(),
                    ThreeDartAverage = Average(g.Sum(r => r.PointsScored), g.Sum(r => r.DartsThrown)),
                    First9Average = Average(g.Sum(r => r.First9Points), g.Sum(r => r.First9Darts)),
                    CheckoutRate = Rate(g.Sum(r => r.CheckoutHits), g.Sum(r => r.CheckoutAttempts))
                })
                .ToList();
        }

        internal static X01SummaryDto BuildSummary(long userId, IReadOnlyList<PlayerLegStatsEntity> rows)
        {
            var matches = rows
                .Select(r => r.Game)
                .DistinctBy(g => g.Id)
                .Where(g => g.Status == GameStatusEnum.Finished)
                .ToList();

            var points = rows.Sum(r => r.PointsScored);
            var darts = rows.Sum(r => r.DartsThrown);
            var attempts = rows.Sum(r => r.CheckoutAttempts);
            var hits = rows.Sum(r => r.CheckoutHits);

            return new X01SummaryDto
            {
                UserId = userId,
                MatchesPlayed = matches.Count,
                MatchesWon = matches.Count(g => rows.Any(r => r.GameId == g.Id && r.ParticipantId == g.WinnerParticipantId)),
                LegsPlayed = rows.Count,
                LegsWon = rows.Count(r => r.Won),
                DartsThrown = darts,
                ThreeDartAverage = Average(points, darts),
                First9Average = Average(rows.Sum(r => r.First9Points), rows.Sum(r => r.First9Darts)),
                CheckoutAttempts = attempts,
                CheckoutHits = hits,
                CheckoutRate = Rate(hits, attempts),
                HighestFinish = rows.Max(r => r.CheckoutScore),
                BestLegDarts = rows.Where(r => r.Won).Select(r => (int?)r.DartsThrown).Min(),
                BestLegAverage = rows.Where(r => r.DartsThrown > 0).Select(r => (decimal?)Average(r.PointsScored, r.DartsThrown)).Max(),
                Count180 = rows.Sum(r => r.Count180),
                Count140Plus = rows.Sum(r => r.Count140Plus),
                Count100Plus = rows.Sum(r => r.Count100Plus)
            };
        }

        // ------------------------------------------------------------------ Doppelquoten

        public async Task<IReadOnlyList<DoubleStatDto>> GetDoublesAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default)
        {
            await EnsureAccessAsync(viewerUserId, userId, ct);
            var games = await _unitOfWork.Statistics.GetGamesAsync(userId, Filter(query, GameModeEnum.X01), ct);

            var attempts = new Dictionary<Dart, (int Attempts, int Hits)>();

            foreach (var game in games)
            {
                var participantIds = UserParticipantIds(game, userId);
                var state = _gameStateProvider.Replay(game);
                if (state.Setup.Settings is not X01Settings { OutMode: X01OutModeEnum.Double } settings || participantIds.Count == 0)
                {
                    continue;
                }

                foreach (var leg in state.Legs)
                {
                    var remaining = state.Setup.Participants.ToDictionary(p => p.Id, _ => settings.StartScore);

                    foreach (var turn in leg.Turns)
                    {
                        var running = remaining[turn.ParticipantId];

                        foreach (var thrown in turn.Darts)
                        {
                            if (participantIds.Contains(turn.ParticipantId) && TryGetFinishingDouble(running, out var target))
                            {
                                var hit = thrown.Dart == target && running - thrown.Dart.Score == 0;
                                var current = attempts.GetValueOrDefault(target);
                                attempts[target] = (current.Attempts + 1, current.Hits + (hit ? 1 : 0));
                            }

                            running -= thrown.Dart.Score;
                        }

                        remaining[turn.ParticipantId] -= turn.Points;
                    }
                }
            }

            return attempts
                .OrderByDescending(a => a.Value.Attempts)
                .ThenBy(a => a.Key.Segment)
                .Select(a => new DoubleStatDto
                {
                    Double = a.Key.ToString(),
                    Attempts = a.Value.Attempts,
                    Hits = a.Value.Hits,
                    HitRate = Rate(a.Value.Hits, a.Value.Attempts)
                })
                .ToList();
        }

        /// <summary>Rest, der mit einem Double (oder Bullseye) direkt beendet werden kann.</summary>
        internal static bool TryGetFinishingDouble(int remaining, out Dart target)
        {
            if (remaining == Dart.Bullseye.Score)
            {
                target = Dart.Bullseye;
                return true;
            }

            if (remaining is >= 2 and <= 40 && remaining % 2 == 0)
            {
                target = Dart.D(remaining / 2);
                return true;
            }

            target = default;
            return false;
        }

        // ------------------------------------------------------------------ Heatmap

        public async Task<HeatmapDto> GetHeatmapAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default)
        {
            await EnsureAccessAsync(viewerUserId, userId, ct);
            var games = await _unitOfWork.Statistics.GetGamesAsync(userId, Filter(query, query.Mode), ct);

            var darts = games
                .SelectMany(g =>
                {
                    var participantIds = UserParticipantIds(g, userId);
                    return g.Darts.Where(d => d.RevokedAtVersion == null && participantIds.Contains(d.ParticipantId));
                })
                .Select(d => (d.ThrowId, Dart: new Dart(d.Segment, d.Multiplier)))
                .ToList();

            var total = darts.Count;
            var positions = new Dictionary<Guid, DartPosition>();
            foreach (var position in await _unitOfWork.Statistics.GetDartPositionsAsync(userId, ct))
            {
                positions[position.ThrowId] = position;
            }

            return new HeatmapDto
            {
                TotalDarts = total,
                Misses = darts.Count(d => d.Dart.IsMiss),
                Points = darts
                    .Where(d => positions.ContainsKey(d.ThrowId))
                    .Select(d => new HeatmapPointDto { X = Math.Round(positions[d.ThrowId].XMm, 1), Y = Math.Round(positions[d.ThrowId].YMm, 1) })
                    .ToList(),
                Cells = darts
                    .Where(d => !d.Dart.IsMiss)
                    .GroupBy(d => d.Dart)
                    .OrderByDescending(g => g.Count())
                    .ThenByDescending(g => g.Key.Score)
                    .Select(g => new HeatmapCellDto
                    {
                        Segment = g.Key.Segment,
                        Multiplier = g.Key.Multiplier,
                        Label = g.Key.ToString(),
                        Count = g.Count(),
                        WithoutPosition = g.Count(d => !positions.ContainsKey(d.ThrowId)),
                        Percent = Rate(g.Count(), total)
                    })
                    .ToList()
            };
        }

        // ------------------------------------------------------------------ Training & Cricket

        public async Task<TrainingStatsDto> GetTrainingAsync(long viewerUserId, long userId, StatisticsQuery query, CancellationToken ct = default)
        {
            await EnsureAccessAsync(viewerUserId, userId, ct);
            var games = await _unitOfWork.Statistics.GetGamesAsync(userId, Filter(query, null), ct);

            var bobsScores = new List<(int Score, bool Completed)>();
            var clock = new List<(bool Completed, int Darts)>();
            var segments = new List<(Dart Target, int Darts, int Hits)>();
            int cricketLegs = 0, cricketWon = 0, cricketMarks = 0, cricketDarts = 0;

            foreach (var game in games.Where(g => g.Mode != GameModeEnum.X01))
            {
                var participantIds = UserParticipantIds(game, userId);
                var state = _gameStateProvider.Replay(game);

                foreach (var participantId in participantIds)
                {
                    var index = IndexOf(state, participantId);
                    var finished = state.IsFinished || state.FinishedInCurrentLeg.Contains(participantId);
                    var dartsThrown = state.Legs.SelectMany(l => l.Turns).Where(t => t.ParticipantId == participantId).Sum(t => t.Darts.Count);

                    switch (state.CurrentLeg)
                    {
                        case Bobs27LegState bobs when finished:
                            bobsScores.Add((bobs.GetScore(index), bobs.HasCompletedAllTargets(index)));
                            break;

                        case AroundTheClockLegState atc when state.IsFinished:
                            clock.Add((atc.GetProgress(index) >= AroundTheClockLegState.Targets.Count, dartsThrown));
                            break;

                        case SegmentTrainingLegState segment when finished:
                            segments.Add((segment.Target, segment.GetDartsThrown(index), segment.GetHits(index)));
                            break;

                        case CricketLegState:
                            foreach (var leg in state.Legs.Where(l => l.WinnerParticipantId != null))
                            {
                                var legDarts = leg.Turns.Where(t => t.ParticipantId == participantId).SelectMany(t => t.Darts).ToList();
                                cricketLegs++;
                                cricketWon += leg.WinnerParticipantId == participantId ? 1 : 0;
                                cricketDarts += legDarts.Count;
                                cricketMarks += legDarts
                                    .Where(d => CricketLegState.IsTarget(d.Dart.Segment))
                                    .Sum(d => d.Dart.Multiplier);
                            }

                            break;
                    }
                }
            }

            var completedClock = clock.Where(c => c.Completed).ToList();

            return new TrainingStatsDto
            {
                Bobs27 = new Bobs27StatsDto
                {
                    Games = bobsScores.Count,
                    BestScore = bobsScores.Count == 0 ? null : bobsScores.Max(b => b.Score),
                    AverageScore = bobsScores.Count == 0 ? null : Math.Round((decimal)bobsScores.Average(b => b.Score), 1),
                    Completed = bobsScores.Count(b => b.Completed)
                },
                AroundTheClock = new AroundTheClockStatsDto
                {
                    Games = clock.Count,
                    Completed = completedClock.Count,
                    BestDarts = completedClock.Count == 0 ? null : completedClock.Min(c => c.Darts),
                    AverageDarts = completedClock.Count == 0 ? null : Math.Round((decimal)completedClock.Average(c => c.Darts), 1)
                },
                SegmentTraining = segments
                    .GroupBy(s => s.Target)
                    .Select(g => new SegmentTrainingStatsDto
                    {
                        Target = g.Key.ToString(),
                        Sessions = g.Count(),
                        Darts = g.Sum(s => s.Darts),
                        Hits = g.Sum(s => s.Hits),
                        HitRate = Rate(g.Sum(s => s.Hits), g.Sum(s => s.Darts)),
                        BestSessionHitRate = g.Max(s => Rate(s.Hits, s.Darts))
                    })
                    .OrderByDescending(s => s.Sessions)
                    .ToList(),
                Cricket = new CricketStatsDto
                {
                    LegsPlayed = cricketLegs,
                    LegsWon = cricketWon,
                    MarksPerRound = cricketDarts == 0 ? 0 : Math.Round(cricketMarks * 3m / cricketDarts, 2)
                }
            };
        }

        // ------------------------------------------------------------------ Hilfen

        private async Task EnsureAccessAsync(long viewerUserId, long userId, CancellationToken ct)
        {
            if (!await _accessChecker.CanSeeFieldAsync(userId, viewerUserId, ProfileFieldEnum.Statistics, ct))
            {
                // 404 statt 403: nicht verraten, ob es den Spieler gibt.
                throw new ProfileException(ProfileErrorTypeEnum.ProfileNotFound, "Statistiken nicht gefunden.");
            }
        }

        private static StatisticsFilter Filter(StatisticsQuery query, GameModeEnum? mode) => new()
        {
            From = query.From,
            To = query.To,
            Mode = mode,
            Kind = query.Kind,
            ExcludeBotGames = query.ExcludeBotGames
        };

        private static HashSet<long> UserParticipantIds(GameEntity game, long userId)
            => game.Participants
                .Where(p => p.UserId == userId && p.Type == ParticipantTypeEnum.User)
                .Select(p => p.Id)
                .ToHashSet();

        private static int IndexOf(GameState state, long participantId)
        {
            for (var i = 0; i < state.Setup.Participants.Count; i++)
            {
                if (state.Setup.Participants[i].Id == participantId)
                {
                    return i;
                }
            }

            throw new InvalidOperationException($"Teilnehmer {participantId} gehört nicht zum Spiel.");
        }

        internal static DateTime PeriodStart(DateTime timestamp, StatisticsPeriodEnum period) => period switch
        {
            StatisticsPeriodEnum.Day => DateTime.SpecifyKind(timestamp.Date, DateTimeKind.Utc),
            StatisticsPeriodEnum.Month => new DateTime(timestamp.Year, timestamp.Month, 1, 0, 0, 0, DateTimeKind.Utc),
            _ => DateTime.SpecifyKind(timestamp.Date.AddDays(-(((int)timestamp.DayOfWeek + 6) % 7)), DateTimeKind.Utc)
        };

        internal static decimal Average(int points, int darts) => darts == 0 ? 0 : Math.Round(points * 3m / darts, 2);

        internal static decimal Rate(int hits, int attempts) => attempts == 0 ? 0 : Math.Round(hits * 100m / attempts, 1);
    }
}
