using Logic.Game.Announcements;
using Logic.Game.Settings;
using Logic.Shared;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Bots;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Game;
using Shared.Models.Entities.Device;
using Shared.Models.Internal.Device;
using Shared.Models.External;
using Shared.Models.External.Game;
using Shared.Models.Internal;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Game
{
    /// <summary>
    /// Lokale Spiele: Anlage, Würfe über die Throw-Engine, Undo/Redo, Bot-Würfe, Spielstand und Leg-Statistiken.
    /// Der Spielstand wird nie gespeichert, sondern immer aus den Darts berechnet.
    /// </summary>
    public class GameLogic : ALogicBase, IGameLogic
    {
        private const int MaxParticipants = 8;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IThrowEngine _engine;
        private readonly IBotPlayer _bot;
        private readonly IBotBrain _brain;
        private readonly IBotCatalog _bots;
        private readonly IBotLearning _learning;
        private readonly IGameStatsCalculator _stats;
        private readonly IGameNotifier _notifier;
        private readonly IPresenceTracker _presence;
        private readonly TimeProvider _time;

        /// <summary>So lange muss der Spieler am Zug getrennt sein, bevor der Gegner den Sieg beanspruchen kann.</summary>
        public static readonly TimeSpan DisconnectTimeout = TimeSpan.FromMinutes(5);

        public GameLogic(
            IUnitOfWork unitOfWork,
            IThrowEngine engine,
            IBotPlayer bot,
            IBotBrain brain,
            IBotCatalog bots,
            IBotLearning learning,
            IGameStatsCalculator stats,
            IGameNotifier notifier,
            IPresenceTracker presence,
            TimeProvider time)
        {
            _unitOfWork = unitOfWork;
            _engine = engine;
            _bot = bot;
            _brain = brain;
            _bots = bots;
            _learning = learning;
            _stats = stats;
            _notifier = notifier;
            _presence = presence;
            _time = time;
        }

        private DateTime Now => _time.GetUtcNow().UtcDateTime;

        // ------------------------------------------------------------------ Anlage

        public Task<GameStateDto> CreateGameAsync(long userId, CreateGameRequest request, CancellationToken ct = default)
            => CreateGameAsync(GameActor.User(userId), request, ct);

        /// <summary>
        /// Benutzer: sich selbst, Gäste und Bots. Eingabegerät: verbundene Spieler (aktive Sitzung), Gäste und Bots.
        /// </summary>
        public async Task<GameStateDto> CreateGameAsync(GameActor actor, CreateGameRequest request, CancellationToken ct = default)
        {
            var settings = BuildSettings(request);

            if (request.Participants.Count is < 1 or > MaxParticipants)
            {
                throw Invalid($"Ein Spiel braucht 1 bis {MaxParticipants} Teilnehmer.");
            }

            if (request.StartingParticipantIndex < 0 || request.StartingParticipantIndex >= request.Participants.Count)
            {
                throw Invalid("Ungültiger Startspieler.");
            }

            var game = new GameEntity
            {
                Mode = request.Mode,
                Kind = ResolveKind(request.Kind, request.Mode),
                Status = GameStatusEnum.InProgress,
                SettingsJson = GameSettingsSerializer.Serialize(settings),
                StartingParticipantIndex = request.StartingParticipantIndex,
                CreatedByUserId = actor.UserId,
                CreatedByDeviceId = actor.DeviceId,
                InputMode = request.InputMode,
                DetectionReview = request.DetectionReview
            };
            await EnsureCameraAsync(actor, request.InputMode, ct);

            var sessions = await ActiveSessionsAsync(actor, ct);
            var sessionUserIds = sessions.Select(s => s.UserId).ToHashSet();
            var userIds = new HashSet<long>();
            for (var order = 0; order < request.Participants.Count; order++)
            {
                game.Participants.Add(await BuildParticipantAsync(request.Participants[order], order, actor, sessionUserIds, userIds, ct));
            }

            if (HasCaller(game))
            {
                var starter = game.Participants.First(p => p.Order == game.StartingParticipantIndex);
                Announce(game, 0, AnnouncementBuilder.ForStart(settings, CallNameOf(starter)));
            }

            await _unitOfWork.Games.AddAsync(game, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return ToDto(game, _engine.Replay(BuildSetup(game), BuildLog(game)));
        }

        /// <summary>Standard-Bereich, wenn der Client keinen angibt: Trainingsmodi → Training, sonst Lokal.</summary>
        public static GameKindEnum KindFor(GameModeEnum mode) => mode switch
        {
            GameModeEnum.AroundTheClock or GameModeEnum.Bobs27 or GameModeEnum.SegmentTraining => GameKindEnum.Training,
            _ => GameKindEnum.Match
        };

        /// <summary>Welche Modi in welchem Bereich (an einem Gerät) gespielt werden können.</summary>
        public static bool IsAllowed(GameKindEnum kind, GameModeEnum mode) => kind switch
        {
            GameKindEnum.Match => mode is GameModeEnum.X01 or GameModeEnum.Cricket or GameModeEnum.AroundTheClock,
            GameKindEnum.Training => mode is GameModeEnum.X01 or GameModeEnum.AroundTheClock or GameModeEnum.Bobs27 or GameModeEnum.SegmentTraining,
            _ => false
        };

        private static GameKindEnum ResolveKind(GameKindEnum? requested, GameModeEnum mode)
        {
            var kind = requested ?? KindFor(mode);
            return IsAllowed(kind, mode) ? kind : throw Invalid($"{mode} ist im Bereich {kind} nicht verfügbar.");
        }

        // ------------------------------------------------------------------ Lesen

        public Task<GameStateDto> GetStateAsync(long userId, long gameId, CancellationToken ct = default)
            => GetStateAsync(GameActor.User(userId), gameId, ct);

        public async Task<GameStateDto> GetStateAsync(GameActor actor, long gameId, CancellationToken ct = default)
        {
            var game = await LoadAsync(actor, gameId, ct);
            return ToDto(game, _engine.Replay(BuildSetup(game), BuildLog(game)));
        }

        public async Task<PagedResult<GameSummaryDto>> GetGamesAsync(long userId, GameListQuery query, CancellationToken ct = default)
        {
            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, 100);
            var (items, total) = await _unitOfWork.Games.GetForUserAsync(userId, query.Kind, (page - 1) * pageSize, pageSize, ct);

            return new PagedResult<GameSummaryDto>
            {
                Items = items.Select(g => new GameSummaryDto
                {
                    GameId = g.Id,
                    Mode = g.Mode,
                    Kind = g.Kind,
                    Status = g.Status,
                    Participants = g.Participants.OrderBy(p => p.Order).Select(NameOf).ToList(),
                    WinnerName = g.Participants.FirstOrDefault(p => p.Id == g.WinnerParticipantId) is { } winner ? NameOf(winner) : null,
                    StartedAt = g.CreatedAt,
                    FinishedAt = g.FinishedAt
                }).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = total
            };
        }

        // ------------------------------------------------------------------ Würfe

        public Task<ThrowResponseDto> ThrowAsync(long userId, long gameId, ThrowRequest request, CancellationToken ct = default)
            => ThrowAsync(GameActor.User(userId), gameId, request, ct);

        public async Task<ThrowResponseDto> ThrowAsync(GameActor actor, long gameId, ThrowRequest request, CancellationToken ct = default)
        {
            var game = await LoadAsync(actor, gameId, ct);
            EnsureNotEndedEarly(game);
            await EnsureNoOpenVisitAsync(game, ct);
            var sessions = await ActiveSessionsAsync(actor, ct);

            // Jeder gibt nur seine eigenen Darts ein (Gäste/Bots: der Ersteller bzw. das Eingabegerät).
            if (game.Participants.FirstOrDefault(p => p.Id == request.ParticipantId) is { } participant
                && !MayEnterFor(game, participant, actor, sessions))
            {
                throw new GameException(GameErrorTypeEnum.NotAllowed, "Du kannst nur deine eigenen Darts eingeben.");
            }

            var command = new ThrowCommand(request.ThrowId, request.ParticipantId, request.ExpectedVersion, request.Segment, request.Multiplier);

            return await ApplyAsync(game, actor, sessions, (setup, log) => _engine.Submit(setup, log, command), ct);
        }

        public Task<ThrowResponseDto> UndoAsync(long userId, long gameId, VersionRequest request, CancellationToken ct = default)
            => UndoAsync(GameActor.User(userId), gameId, request, ct);

        public async Task<ThrowResponseDto> UndoAsync(GameActor actor, long gameId, VersionRequest request, CancellationToken ct = default)
        {
            var game = await LoadAsync(actor, gameId, ct);
            EnsureNotEndedEarly(game);
            await EnsureNoOpenVisitAsync(game, ct);
            var sessions = await ActiveSessionsAsync(actor, ct);

            // Nur den eigenen zuletzt geworfenen Dart zurücknehmen.
            var last = game.Darts.Where(d => d.RevokedAtVersion == null).MaxBy(d => d.Sequence);
            EnsureOwnDart(game, last?.ParticipantId, actor, sessions);

            return await ApplyAsync(game, actor, sessions, (setup, log) => _engine.Undo(setup, log, new UndoCommand(request.ExpectedVersion)), ct);
        }

        public Task<ThrowResponseDto> RedoAsync(long userId, long gameId, VersionRequest request, CancellationToken ct = default)
            => RedoAsync(GameActor.User(userId), gameId, request, ct);

        public async Task<ThrowResponseDto> RedoAsync(GameActor actor, long gameId, VersionRequest request, CancellationToken ct = default)
        {
            var game = await LoadAsync(actor, gameId, ct);
            EnsureNotEndedEarly(game);
            await EnsureNoOpenVisitAsync(game, ct);
            var sessions = await ActiveSessionsAsync(actor, ct);

            // Nur den eigenen zuletzt zurückgenommenen Dart wiederherstellen.
            var lastUndone = game.Darts.Where(d => d.RevokedAtVersion != null).MaxBy(d => d.RevokedAtVersion);
            EnsureOwnDart(game, lastUndone?.ParticipantId, actor, sessions);

            return await ApplyAsync(game, actor, sessions, (setup, log) => _engine.Redo(setup, log, new RedoCommand(request.ExpectedVersion)), ct);
        }

        public Task<ThrowResponseDto> BotThrowAsync(long userId, long gameId, VersionRequest request, CancellationToken ct = default)
            => BotThrowAsync(GameActor.User(userId), gameId, request, ct);

        public async Task<ThrowResponseDto> BotThrowAsync(GameActor actor, long gameId, VersionRequest request, CancellationToken ct = default)
        {
            var game = await LoadAsync(actor, gameId, ct);
            EnsureNotEndedEarly(game);
            await EnsureNoOpenVisitAsync(game, ct);

            // Bots gehören zum Spiel des Erstellers (Benutzer oder Eingabegerät) – nur er lässt sie werfen.
            if (!IsCreator(game, actor))
            {
                throw new GameException(GameErrorTypeEnum.NotAllowed, "Nur der Ersteller lässt den Bot werfen.");
            }

            var sessions = await ActiveSessionsAsync(actor, ct);
            return await ApplyAsync(game, actor, sessions, (setup, log) =>
            {
                var state = _engine.Replay(setup, log);
                var participants = game.Participants.OrderBy(p => p.Order).ToList();
                var index = participants.FindIndex(p => p.Id == state.CurrentParticipantId);

                if (index < 0 || participants[index].Type != ParticipantTypeEnum.Bot)
                {
                    throw new GameException(GameErrorTypeEnum.NotBotTurn, "Es ist kein Bot am Zug.");
                }

                // Bots mit Profil denken über das Bot-Gehirn, alte Stufen-Bots unverändert über den SimpleBot.
                var participant = participants[index];
                var dart = BotProfileJson.Deserialize(participant.BotProfileJson) is { } profile
                    ? _brain.NextDart(new BotContext(state, index, profile,
                        BotSeed(game.Id, state.LastActiveSequence, participant.Id), BotSeed(game.Id, 0, participant.Id)))
                    : _bot.Throw(_bot.ChooseTarget(state, index), participant.BotLevel ?? 3);

                // Neue ThrowId je Anfrage: Wiederholungen scheitern an der Version (Conflict) – der Bot wirft nie doppelt.
                var command = new ThrowCommand(Guid.NewGuid(), participants[index].Id, request.ExpectedVersion, dart.Segment, dart.Multiplier);
                return _engine.Submit(setup, log, command);
            }, ct);
        }

        // ------------------------------------------------------------------ Caller

        public Task<AnnouncementsDto> GetAnnouncementsAsync(GameActor actor, long gameId, int after, CancellationToken ct = default)
            => GetAnnouncementsAsync(actor, gameId, after, GameInputModeEnum.Manual, ct);

        public async Task<AnnouncementsDto> GetAnnouncementsAsync(GameActor actor, long gameId, int after, GameInputModeEnum speaker, CancellationToken ct = default)
        {
            await LoadAsync(actor, gameId, ct); // prüft den Zugriff
            var announcements = await _unitOfWork.Games.GetAnnouncementsAsync(gameId, after, ct);
            var oldest = Now - AnnouncementRules.MaxAge;

            return new AnnouncementsDto
            {
                GameId = gameId,
                Cursor = announcements.Count == 0 ? after : announcements[^1].Sequence,
                Items = announcements
                    .Where(a => a.Speaker == speaker && a.CreatedAt >= oldest)
                    .Select(a => new AnnouncementDto { Sequence = a.Sequence, Kind = a.Kind, Text = a.Text })
                    .ToList()
            };
        }

        public async Task<GameStateDto> SetInputModeAsync(GameActor actor, long gameId, GameInputModeEnum inputMode, CancellationToken ct = default)
        {
            var game = await LoadAsync(actor, gameId, ct);
            if (!IsCreator(game, actor))
            {
                throw new GameException(GameErrorTypeEnum.NotAllowed, "Die Eingabe stellt nur das Board um.");
            }

            EnsureNotEndedEarly(game);
            await EnsureNoOpenVisitAsync(game, ct);
            await EnsureCameraAsync(actor, inputMode, ct);

            if (game.InputMode != inputMode)
            {
                game.InputMode = inputMode;
                game.Version++; // ein gleichzeitiger Wurf läuft in einen Konflikt statt beim falschen Sprecher zu landen
                await _unitOfWork.SaveChangesAsync(ct);
            }

            var dto = ToDto(game, _engine.Replay(BuildSetup(game), BuildLog(game)));
            await NotifyAsync(game, dto, ct);
            await NotifyCameraAsync(game, ct);
            return dto;
        }

        private async Task EnsureCameraAsync(GameActor actor, GameInputModeEnum inputMode, CancellationToken ct)
        {
            if (inputMode == GameInputModeEnum.Automatic
                && (actor.DeviceId is not { } deviceId || await _unitOfWork.BoardSensors.GetByDeviceAsync(deviceId, ct) == null))
            {
                throw Invalid("Mit diesem Board ist keine Kamera gekoppelt.");
            }
        }

        /// <summary>Angesagt wird am Board und beim Zuschauen reiner Bot-Duelle; am eigenen Handy bleibt es still.</summary>
        private static bool HasCaller(GameEntity game)
            => game.CreatedByDeviceId != null || game.Participants.All(p => p.Type == ParticipantTypeEnum.Bot);

        private static string CallNameOf(GameParticipantEntity participant)
            => participant is { Type: ParticipantTypeEnum.Bot, BotKey: null } ? "Bot" : NameOf(participant);

        private static void Announce(GameEntity game, int turnNumber, IEnumerable<Announcement> lines)
        {
            foreach (var line in lines)
            {
                game.Announcements.Add(new GameAnnouncementEntity
                {
                    Game = game,
                    Sequence = ++game.AnnouncementCount,
                    TurnNumber = turnNumber,
                    Kind = line.Kind,
                    Text = line.Text,
                    Speaker = game.InputMode
                });
            }
        }

        /// <summary>Sagt die Aufnahme an, die seit <paramref name="before"/> abgeschlossen wurde.</summary>
        private async Task AnnounceTurnAsync(GameEntity game, GameState before, GameState after, CancellationToken ct)
        {
            if (!HasCaller(game))
            {
                return;
            }

            var byId = game.Participants.ToDictionary(p => p.Id, CallNameOf);
            var lines = AnnouncementBuilder.ForTurn(before, after, id => byId[id]);
            if (lines.Count == 0)
            {
                return;
            }

            // Undo/Redo schließt dieselbe Aufnahme erneut ab: nur ansagen, wenn sich dabei etwas geändert hat.
            var turnNumber = AnnouncementBuilder.CompletedTurns(after);
            var recent = await _unitOfWork.Games.GetAnnouncementsAsync(game.Id, Math.Max(0, game.AnnouncementCount - lines.Count), ct);
            if (recent.Count == lines.Count && recent.All(a => a.TurnNumber == turnNumber) && recent.Select(a => a.Text).SequenceEqual(lines.Select(l => l.Text)))
            {
                return;
            }

            Announce(game, turnNumber, lines);
        }

        // ------------------------------------------------------------------ Kamera am Board

        public async Task<TurnStart?> GetTurnStartAsync(GameActor actor, long gameId, CancellationToken ct = default)
        {
            var game = await LoadAsync(actor, gameId, ct);
            var state = _engine.Replay(BuildSetup(game), BuildLog(game));
            if (game.InputMode != GameInputModeEnum.Automatic || game.EndReason != GameEndReasonEnum.Regular
                || state.CurrentParticipantId is not { } participantId)
            {
                return null;
            }

            var isBot = game.Participants.First(p => p.Id == participantId).Type == ParticipantTypeEnum.Bot;
            return new TurnStart(participantId, state.LastActiveSequence, isBot, game.DetectionReview);
        }

        public async Task<TurnResult> SetTurnAsync(GameActor actor, long gameId, SetTurnCommand command, CancellationToken ct = default)
        {
            var game = await LoadAsync(actor, gameId, ct);
            EnsureNotEndedEarly(game);
            var sessions = await ActiveSessionsAsync(actor, ct);

            var participant = game.Participants.FirstOrDefault(p => p.Id == command.ParticipantId);
            if (participant == null || participant.Type == ParticipantTypeEnum.Bot || !MayEnterFor(game, participant, actor, sessions))
            {
                throw new GameException(GameErrorTypeEnum.NotAllowed, "Für diesen Spieler darf das Board keine Darts eingeben.");
            }

            TurnResult? turn = null;
            var response = await ApplyAsync(game, actor, sessions, (setup, log) =>
            {
                turn = _engine.SetTurn(setup, log, command);
                return turn.Result;
            }, ct,
            // Angesagt wird erst die bestätigte Aufnahme, dann aber im Ganzen.
            announceSince: (setup, log) => command.Confirm && turn!.MissingDarts == 0
                ? _engine.Replay(setup, log with { Darts = log.Darts.Where(d => d.Sequence <= command.AfterSequence).ToList() })
                : null);

            return response.Status switch
            {
                ThrowStatusEnum.Conflict => throw new ConcurrencyConflictException("Der Spielstand hat sich geändert.", new InvalidOperationException("games.Version")),
                ThrowStatusEnum.Rejected => throw new GameException(GameErrorTypeEnum.NotAllowed, "Die Aufnahme passt nicht mehr zum Spielstand."),
                _ => turn!
            };
        }

        /// <summary>
        /// Solange die Darts einer Kamera-Aufnahme stecken, ändert nur die Kamera bzw. die Korrektur am Board den Stand.
        /// Sonst würde z. B. ein Bot sofort weiterwerfen und die Aufnahme gegen Korrekturen sperren.
        /// </summary>
        private async Task EnsureNoOpenVisitAsync(GameEntity game, CancellationToken ct)
        {
            if (game.CreatedByDeviceId != null && await _unitOfWork.BoardVisits.HasOpenAsync(game.Id, ct))
            {
                throw new GameException(GameErrorTypeEnum.VisitOpen, "Die Kamera erfasst gerade diese Aufnahme. Korrigiere sie dort oder schließe sie ab.");
            }
        }

        // ------------------------------------------------------------------ Mitspieler mit Konto

        public async Task<GameStateDto> ForfeitAsync(long userId, long gameId, CancellationToken ct = default)
        {
            var game = await LoadAsync(GameActor.User(userId), gameId, ct);
            EnsureNotEndedEarly(game);
            var state = _engine.Replay(BuildSetup(game), BuildLog(game));
            if (state.IsFinished)
            {
                throw new GameException(GameErrorTypeEnum.GameOver, "Das Spiel ist bereits beendet.");
            }

            // Aufgeben nur im Duell gegen einen anderen Spieler mit Konto (gegen Gäste/Bots einfach abbrechen).
            var me = game.Participants.FirstOrDefault(p => p.UserId == userId);
            var opponent = game.Participants.Count == 2 ? game.Participants.FirstOrDefault(p => p != me) : null;
            if (me == null || opponent?.Type != ParticipantTypeEnum.User)
            {
                throw new GameException(GameErrorTypeEnum.NotAllowed, "Aufgeben gibt es nur im Duell gegen einen Mitspieler mit Konto.");
            }

            return await EndEarlyAsync(game, GameEndReasonEnum.Forfeit, opponent.Id, ct);
        }

        public async Task<GameStateDto> ClaimTimeoutWinAsync(long userId, long gameId, CancellationToken ct = default)
        {
            var game = await LoadAsync(GameActor.User(userId), gameId, ct);
            EnsureNotEndedEarly(game);
            var state = _engine.Replay(BuildSetup(game), BuildLog(game));
            if (state.IsFinished)
            {
                throw new GameException(GameErrorTypeEnum.GameOver, "Das Spiel ist bereits beendet.");
            }

            var me = game.Participants.FirstOrDefault(p => p.UserId == userId)
                     ?? throw new GameException(GameErrorTypeEnum.NotAllowed, "Du spielst in diesem Spiel nicht mit.");
            var atTurn = game.Participants.FirstOrDefault(p => p.Id == state.CurrentParticipantId);

            if (atTurn == null || atTurn.Id == me.Id || atTurn.UserId is not { } opponentUserId)
            {
                throw new GameException(GameErrorTypeEnum.NotAllowed, "Du kannst nur gewinnen, wenn dein Gegner am Zug ist.");
            }

            var offlineSince = _presence.OfflineSince(opponentUserId);
            if (offlineSince == null || Now - offlineSince.Value < DisconnectTimeout)
            {
                throw new GameException(GameErrorTypeEnum.NotAllowed,
                    $"Dein Gegner ist nicht lange genug getrennt (mindestens {DisconnectTimeout.TotalMinutes:0} Minuten).");
            }

            return await EndEarlyAsync(game, GameEndReasonEnum.Timeout, me.Id, ct);
        }

        /// <summary>Beendet das Spiel vorzeitig (Aufgabe, Zeitüberschreitung) und benachrichtigt alle.</summary>
        private async Task<GameStateDto> EndEarlyAsync(GameEntity game, GameEndReasonEnum reason, long winnerParticipantId, CancellationToken ct)
        {
            game.Status = GameStatusEnum.Finished;
            game.EndReason = reason;
            game.WinnerParticipantId = winnerParticipantId;
            game.FinishedAt = Now;
            // Neue Version: offene Anfragen der Gegenseite laufen in einen Konflikt und laden den Stand neu.
            game.Version++;

            try
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                throw new GameException(GameErrorTypeEnum.GameOver, "Der Spielstand hat sich geändert. Bitte neu laden.");
            }

            var dto = ToDto(game, _engine.Replay(BuildSetup(game), BuildLog(game)));
            await NotifyAsync(game, dto, ct);
            return dto;
        }

        /// <summary>Live-Stand an alle Zuschauer des Spiels; bei Online-Spielen zusätzlich Übersicht der Teilnehmer aktualisieren.</summary>
        private async Task NotifyAsync(GameEntity game, GameStateDto dto, CancellationToken ct)
        {
            try
            {
                await _notifier.GameChangedAsync(dto, ct);

                // Mehrere Spieler mit Konto: deren Übersicht ("Du bist am Zug") aktualisieren.
                var userIds = game.Participants.Where(p => p.UserId != null).Select(p => p.UserId!.Value).ToList();
                if (userIds.Count > 1)
                {
                    await _notifier.OnlineChangedAsync(userIds, gameId: game.Id, ct: ct);
                }
            }
            catch
            {
                // Benachrichtigungen sind "best effort": Der Wurf ist gespeichert, Clients laden bei Bedarf nach.
            }
        }

        public async Task<IReadOnlyList<long>> GetActiveOnlineGameIdsAsync(long userId, CancellationToken ct = default)
            => (await _unitOfWork.Games.GetActiveOnlineForUserAsync(userId, ct)).Select(g => g.Id).ToList();

        public void ValidateOnlineSettings(GameModeEnum mode, X01SettingsDto? x01, CricketSettingsDto? cricket)
        {
            if (mode is not (GameModeEnum.X01 or GameModeEnum.Cricket or GameModeEnum.AroundTheClock))
            {
                throw Invalid("Online sind X01, Cricket und Around the Clock spielbar.");
            }

            BuildSettings(new CreateGameRequest { Mode = mode, X01 = x01, Cricket = cricket });
        }

        public async Task<GameStateDto> CreateOnlineGameAsync(OnlineGameSetup setup, CancellationToken ct = default)
        {
            var settings = BuildSettings(new CreateGameRequest { Mode = setup.Mode, X01 = setup.X01, Cricket = setup.Cricket });

            if (setup.UserIdsInOrder.Count < 2 || setup.UserIdsInOrder.Distinct().Count() != setup.UserIdsInOrder.Count)
            {
                throw Invalid("Ein Online-Spiel braucht mindestens zwei verschiedene Spieler.");
            }

            var game = new GameEntity
            {
                Mode = setup.Mode,
                Kind = GameKindEnum.Match,
                Status = GameStatusEnum.InProgress,
                SettingsJson = GameSettingsSerializer.Serialize(settings),
                StartingParticipantIndex = Math.Clamp(setup.StartingParticipantIndex, 0, setup.UserIdsInOrder.Count - 1),
                CreatedByUserId = setup.HostUserId
            };

            for (var order = 0; order < setup.UserIdsInOrder.Count; order++)
            {
                var user = await _unitOfWork.Users.GetByIdAsync(setup.UserIdsInOrder[order], ct);
                if (user == null || !user.IsActive || !user.IsActivated)
                {
                    throw new GameException(GameErrorTypeEnum.ParticipantNotFound, "Ein Spieler ist nicht mehr verfügbar.");
                }

                game.Participants.Add(new GameParticipantEntity { Order = order, Type = ParticipantTypeEnum.User, UserId = user.Id, User = user });
            }

            await _unitOfWork.Games.AddAsync(game, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return ToDto(game, _engine.Replay(BuildSetup(game), BuildLog(game)));
        }

        private static void EnsureNotEndedEarly(GameEntity game)
        {
            if (game.EndReason != GameEndReasonEnum.Regular)
            {
                throw new GameException(GameErrorTypeEnum.GameOver, "Das Spiel ist bereits beendet.");
            }
        }

        /// <summary>
        /// Wer darf für einen Teilnehmer Darts eingeben? Spieler mit Konto nur selbst; Gäste und Bots der Ersteller
        /// (später zusätzlich: Eingabegerät mit aktiver Sitzung, siehe docs/play-concept.md).
        /// </summary>
        public static bool MayEnterFor(GameEntity game, GameParticipantEntity participant, long userId)
            => MayEnterFor(game, participant, GameActor.User(userId), []);

        /// <summary>
        /// Spieler mit Konto: er selbst oder das Eingabegerät des Spiels, solange er dort verbunden ist.
        /// Gäste und Bots: der Ersteller (Benutzer bzw. Eingabegerät).
        /// </summary>
        public static bool MayEnterFor(GameEntity game, GameParticipantEntity participant, GameActor actor, IReadOnlyCollection<InputDeviceSessionEntity> deviceSessions)
        {
            if (participant.Type != ParticipantTypeEnum.User)
            {
                return IsCreator(game, actor);
            }

            if (participant.UserId == actor.UserId && actor.UserId != null)
            {
                return true;
            }

            return actor.IsDevice
                   && game.CreatedByDeviceId == actor.DeviceId
                   && deviceSessions.Any(s => s.UserId == participant.UserId);
        }

        private static bool IsCreator(GameEntity game, GameActor actor)
            => game.CreatedByDeviceId != null
                ? game.CreatedByDeviceId == actor.DeviceId
                : actor.UserId != null && game.CreatedByUserId == actor.UserId;

        /// <summary>Aktive Sitzungen des handelnden Eingabegeräts (leer für Benutzer).</summary>
        private async Task<IReadOnlyList<InputDeviceSessionEntity>> ActiveSessionsAsync(GameActor actor, CancellationToken ct)
            => actor.DeviceId is { } deviceId
                ? await _unitOfWork.InputDevices.GetActiveSessionsAsync(deviceId, Now - DeviceRules.SessionIdleTimeout, ct)
                : Array.Empty<InputDeviceSessionEntity>();

        private static void EnsureOwnDart(GameEntity game, long? participantId, GameActor actor, IReadOnlyCollection<InputDeviceSessionEntity> sessions)
        {
            var participant = game.Participants.FirstOrDefault(p => p.Id == participantId);
            if (participant != null && !MayEnterFor(game, participant, actor, sessions))
            {
                throw new GameException(GameErrorTypeEnum.NotAllowed, "Du kannst nur deine eigenen Darts zurücknehmen.");
            }
        }

        // ------------------------------------------------------------------ Kern: Ergebnis übernehmen

        private async Task<ThrowResponseDto> ApplyAsync(
            GameEntity game,
            GameActor actor,
            IReadOnlyList<InputDeviceSessionEntity> deviceSessions,
            Func<GameSetup, ThrowLog, ThrowResult> operation,
            CancellationToken ct,
            Func<GameSetup, ThrowLog, GameState?>? announceSince = null)
        {
            var setup = BuildSetup(game);
            var log = BuildLog(game);
            var result = operation(setup, log);

            if (result.Status != ThrowStatusEnum.Accepted)
            {
                return ToResponse(game, result);
            }

            foreach (var dart in result.Log.Darts)
            {
                PersistDartChange(game, dart, actor.UserId);
            }

            // Eingabegerät: Aktivität hält die Sitzungen der mitspielenden Spieler offen.
            var playerIds = game.Participants.Where(p => p.UserId != null).Select(p => p.UserId!.Value).ToHashSet();
            foreach (var session in deviceSessions.Where(s => playerIds.Contains(s.UserId)))
            {
                session.LastActivityAt = Now;
            }

            game.Version = result.Log.Version;
            game.ConfirmedThroughSequence = result.Log.ConfirmedThroughSequence;
            game.Status = result.State.IsFinished ? GameStatusEnum.Finished : GameStatusEnum.InProgress;
            game.WinnerParticipantId = result.State.WinnerParticipantId;
            game.FinishedAt = result.State.IsFinished ? game.FinishedAt ?? DateTime.UtcNow : null;

            await SyncLegStatsAsync(game, result.State, ct);

            // Stand, ab dem angesagt wird; null = (noch) keine Ansage.
            var since = announceSince == null ? _engine.Replay(setup, log) : announceSince(setup, log);
            if (since != null)
            {
                await AnnounceTurnAsync(game, since, result.State, ct);
            }

            // Eigene Bots lernen aus dem beendeten Spiel – in derselben Transaktion wie der letzte Dart.
            // Reine Bot-Duelle zählen nicht (sonst ließen sich Bots im Schnelldurchlauf hochzüchten).
            if (result.State.IsFinished
                && game.Participants.Any(p => p.BotId != null)
                && game.Participants.Any(p => p.Type != ParticipantTypeEnum.Bot))
            {
                await _learning.LearnFromGameAsync(game, result.State, ct);
            }

            try
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                // Paralleler Zugriff (anderes Gerät/Tab): nichts übernommen. Client lädt den Stand neu (GET State).
                return ToResponse(game, result with { Status = ThrowStatusEnum.Conflict, Log = log, State = _engine.Replay(setup, log), Dart = null });
            }

            var response = ToResponse(game, result);
            await NotifyAsync(game, response.State, ct);
            await NotifyCameraAsync(game, ct);

            return response;
        }

        /// <summary>Die Kamera-App wartet auf Ansagen und Spielstand.</summary>
        private async Task NotifyCameraAsync(GameEntity game, CancellationToken ct)
        {
            if (game.CreatedByDeviceId is not { } boardId)
            {
                return;
            }

            try
            {
                await _notifier.AnnouncedAsync(boardId, ct);
            }
            catch
            {
                // "best effort": Die App fragt ohnehin regelmäßig nach.
            }
        }

        /// <summary>Append-only: neuer Dart wird angehängt, Undo/Redo ändern nur die Rücknahme-Markierung.</summary>
        private static void PersistDartChange(GameEntity game, RecordedDart dart, long? userId)
        {
            var existing = game.Darts.FirstOrDefault(d => d.Sequence == dart.Sequence);

            if (existing == null)
            {
                game.Darts.Add(new GameDartEntity
                {
                    GameId = game.Id,
                    ThrowId = dart.ThrowId,
                    Sequence = dart.Sequence,
                    ParticipantId = dart.ParticipantId,
                    Segment = dart.Dart.Segment,
                    Multiplier = dart.Dart.Multiplier,
                    StartsTurn = dart.StartsTurn
                });
                return;
            }

            if (existing.RevokedAtVersion != dart.RevokedAtVersion)
            {
                existing.RevokedAtVersion = dart.RevokedAtVersion;
                existing.RevokedByUserId = dart.IsRevoked ? userId : null;
            }
        }

        /// <summary>Gleicht die gespeicherten Leg-Statistiken registrierter Spieler mit dem berechneten Stand ab (auch nach Undo).</summary>
        private async Task SyncLegStatsAsync(GameEntity game, GameState state, CancellationToken ct)
        {
            var userByParticipant = game.Participants
                .Where(p => p.Type == ParticipantTypeEnum.User && p.UserId != null)
                .ToDictionary(p => p.Id, p => p.UserId!.Value);

            var computed = _stats.Calculate(state)
                .Where(s => userByParticipant.ContainsKey(s.ParticipantId))
                .ToDictionary(s => (s.ParticipantId, s.LegNumber));

            IReadOnlyList<PlayerLegStatsEntity> existing = game.Id == 0
                ? Array.Empty<PlayerLegStatsEntity>()
                : await _unitOfWork.PlayerLegStats.GetByGameAsync(game.Id, ct);

            foreach (var row in existing)
            {
                if (computed.TryGetValue((row.ParticipantId, row.LegNumber), out var stats))
                {
                    Map(stats, row);
                    computed.Remove((row.ParticipantId, row.LegNumber));
                }
                else
                {
                    _unitOfWork.PlayerLegStats.Remove(row);
                }
            }

            foreach (var stats in computed.Values)
            {
                var row = new PlayerLegStatsEntity { GameId = game.Id, UserId = userByParticipant[stats.ParticipantId] };
                Map(stats, row);
                await _unitOfWork.PlayerLegStats.AddAsync(row, ct);
            }
        }

        private static void Map(PlayerLegStats stats, PlayerLegStatsEntity row)
        {
            row.ParticipantId = stats.ParticipantId;
            row.LegNumber = stats.LegNumber;
            row.Won = stats.Won;
            row.DartsThrown = stats.DartsThrown;
            row.PointsScored = stats.PointsScored;
            row.First9Darts = stats.First9Darts;
            row.First9Points = stats.First9Points;
            row.CheckoutAttempts = stats.CheckoutAttempts;
            row.CheckoutHits = stats.CheckoutHits;
            row.CheckoutScore = stats.CheckoutScore;
            row.Count180 = stats.Count180;
            row.Count140Plus = stats.Count140Plus;
            row.Count100Plus = stats.Count100Plus;
        }

        // ------------------------------------------------------------------ Hilfen

        /// <summary>Ersteller und teilnehmende Benutzer sehen das Spiel; wer welche Darts eingibt, prüft <see cref="MayEnterFor"/>.</summary>
        private async Task<GameEntity> LoadAsync(GameActor actor, long gameId, CancellationToken ct)
        {
            var game = await _unitOfWork.Games.GetWithDetailsAsync(gameId, ct);

            // Benutzer: Ersteller oder Teilnehmer. Eingabegerät: nur seine eigenen Spiele.
            var allowed = game != null
                          && (actor.DeviceId is { } deviceId
                              ? game.CreatedByDeviceId == deviceId
                              : game.CreatedByUserId == actor.UserId || game.Participants.Any(p => p.UserId == actor.UserId));

            // 404 statt 403: fremde Spiele werden nicht verraten.
            return allowed ? game! : throw new GameException(GameErrorTypeEnum.GameNotFound, "Spiel nicht gefunden.");
        }

        private static GameSettings BuildSettings(CreateGameRequest request)
        {
            GameSettings settings = request.Mode switch
            {
                GameModeEnum.X01 => request.X01 is { } x01
                    ? new X01Settings { StartScore = x01.StartScore, OutMode = x01.OutMode, LegsToWin = x01.LegsToWin }
                    : throw Invalid("X01-Einstellungen fehlen."),
                GameModeEnum.Cricket => request.Cricket is { } cricket
                    ? new CricketSettings { LegsToWin = cricket.LegsToWin }
                    : throw Invalid("Cricket-Einstellungen fehlen."),
                GameModeEnum.AroundTheClock => new AroundTheClockSettings(),
                GameModeEnum.Bobs27 => new Bobs27Settings(),
                GameModeEnum.SegmentTraining => request.SegmentTraining is { } segment
                    ? new SegmentTrainingSettings { Target = new Dart(segment.TargetSegment, segment.TargetMultiplier), DartCount = segment.DartCount }
                    : throw Invalid("Einstellungen für das Segment-Training fehlen."),
                _ => throw Invalid($"Spielmodus {request.Mode} ist nicht verfügbar.")
            };

            var errors = settings.Validate();
            return errors.Count == 0 ? settings : throw Invalid(string.Join(" ", errors));
        }

        private async Task<GameParticipantEntity> BuildParticipantAsync(CreateParticipantRequest request, int order, GameActor actor, IReadOnlySet<long> sessionUserIds, HashSet<long> userIds, CancellationToken ct)
        {
            switch (request.Type)
            {
                case ParticipantTypeEnum.User:
                {
                    var username = request.Username?.Trim();
                    if (string.IsNullOrEmpty(username))
                    {
                        throw Invalid("Benutzername fehlt.");
                    }

                    // Benutzer: nur man selbst. Eingabegerät: nur verbundene Spieler (aktive Sitzung).
                    // Andere Mitspieler mit Konto kommen per Einladung/Lobby dazu. Gleiche Meldung für "gibt es nicht"
                    // und "ist jemand anderes", damit sich keine Benutzernamen ausprobieren lassen.
                    var user = await _unitOfWork.Users.GetByUsernameAsync(username, ct);
                    var allowed = user != null && (user.Id == actor.UserId || (actor.IsDevice && sessionUserIds.Contains(user.Id)));
                    if (!allowed)
                    {
                        throw Invalid(actor.IsDevice
                            ? "Nur Spieler, die mit diesem Gerät verbunden sind (QR-Code), können mitspielen."
                            : "Mitspieler mit Konto lädst du ein – hier kannst du nur dich selbst, Gäste und Bots eintragen.");
                    }

                    if (!userIds.Add(user!.Id))
                    {
                        throw Invalid($"Spieler \"{username}\" ist doppelt eingetragen.");
                    }

                    return new GameParticipantEntity { Order = order, Type = ParticipantTypeEnum.User, UserId = user.Id, User = user };
                }

                case ParticipantTypeEnum.Guest:
                {
                    var name = request.GuestName?.Trim();
                    return string.IsNullOrEmpty(name)
                        ? throw Invalid("Name des Gasts fehlt.")
                        : new GameParticipantEntity { Order = order, Type = ParticipantTypeEnum.Guest, GuestName = name };
                }

                case ParticipantTypeEnum.Bot:
                    if (request.BotId is { } botId)
                    {
                        // Eigene Bots nur für ihren Besitzer; am Eingabegerät, solange er dort verbunden ist.
                        var bot = await _unitOfWork.Bots.GetByIdAsync(botId, ct);
                        if (bot == null || !(bot.OwnerUserId == actor.UserId || (actor.IsDevice && sessionUserIds.Contains(bot.OwnerUserId))))
                        {
                            throw Invalid("Diesen Bot gibt es nicht.");
                        }

                        var own = (BotProfileJson.Deserialize(bot.ProfileJson) ?? new BotProfile()) with
                        {
                            Key = BotRules.OwnKeyPrefix + bot.Id,
                            Name = bot.Name
                        };
                        return new GameParticipantEntity
                        {
                            Order = order,
                            Type = ParticipantTypeEnum.Bot,
                            BotId = bot.Id,
                            BotKey = own.Key,
                            BotName = own.Name,
                            BotLevel = own.StrengthLevel,
                            BotProfileJson = BotProfileJson.Serialize(own)
                        };
                    }

                    if (!string.IsNullOrWhiteSpace(request.BotKey))
                    {
                        var profile = _bots.Find(request.BotKey.Trim()) ?? throw Invalid("Diesen Bot gibt es nicht.");
                        return new GameParticipantEntity
                        {
                            Order = order,
                            Type = ParticipantTypeEnum.Bot,
                            BotKey = profile.Key,
                            BotName = profile.Name,
                            BotLevel = profile.StrengthLevel,
                            BotProfileJson = BotProfileJson.Serialize(profile)
                        };
                    }

                    return request.BotLevel is >= 1 and <= 5
                        ? new GameParticipantEntity { Order = order, Type = ParticipantTypeEnum.Bot, BotLevel = request.BotLevel }
                        : throw Invalid("Bitte einen Bot auswählen.");

                default:
                    throw Invalid("Ungültiger Teilnehmertyp.");
            }
        }

        /// <summary>Reproduzierbarer Zufall je Bot-Wurf: gleiches Spiel, gleiche Position, gleicher Teilnehmer → gleicher Seed.</summary>
        /// <remarks>Bewusst nicht HashCode.Combine – das ist pro Prozess zufällig.</remarks>
        public static int BotSeed(long gameId, long sequence, long participantId)
        {
            unchecked
            {
                var h = 1469598103934665603UL;
                foreach (var v in new[] { gameId, sequence, participantId })
                {
                    h = (h ^ (ulong)v) * 1099511628211UL;
                }

                return (int)(h ^ (h >> 32));
            }
        }

        private static GameException Invalid(string message) => new(GameErrorTypeEnum.InvalidSetup, message);

        internal static GameSetup BuildSetup(GameEntity game)
        {
            var participants = game.Participants
                .OrderBy(p => p.Order)
                .Select(p => new ParticipantInfo(p.Id, NameOf(p)))
                .ToList();

            return new GameSetup(GameSettingsSerializer.Deserialize(game.Mode, game.SettingsJson), participants, game.StartingParticipantIndex);
        }

        internal static ThrowLog BuildLog(GameEntity game)
            => new(game.Darts
                    .OrderBy(d => d.Sequence)
                    .Select(d => new RecordedDart(d.ThrowId, d.Sequence, d.ParticipantId, new Dart(d.Segment, d.Multiplier), d.StartsTurn, d.RevokedAtVersion))
                    .ToList(),
                game.Version,
                game.ConfirmedThroughSequence);

        private static string NameOf(GameParticipantEntity participant) => participant.Type switch
        {
            ParticipantTypeEnum.User => participant.User?.Username ?? $"Spieler {participant.UserId}",
            ParticipantTypeEnum.Guest => participant.GuestName ?? "Gast",
            _ => participant.BotName ?? $"Bot (Stufe {participant.BotLevel})"
        };

        // ------------------------------------------------------------------ Mapping

        private static ThrowResponseDto ToResponse(GameEntity game, ThrowResult result) => new()
        {
            Status = result.Status,
            RejectReason = result.RejectReason,
            Dart = result.Dart is { } d ? ToDto(d.Dart) : null,
            State = ToDto(game, result.State)
        };

        private static GameStateDto ToDto(GameEntity game, GameState state)
        {
            var participants = game.Participants.OrderBy(p => p.Order).ToList();
            var settings = state.Setup.Settings;
            var endedEarly = game.EndReason != GameEndReasonEnum.Regular;

            return new GameStateDto
            {
                GameId = game.Id,
                Mode = game.Mode,
                Kind = game.Kind,
                CreatedByUserId = game.CreatedByUserId,
                CreatedByDeviceId = game.CreatedByDeviceId,
                Status = state.IsFinished || endedEarly ? GameStatusEnum.Finished : GameStatusEnum.InProgress,
                EndReason = game.EndReason,
                Version = state.Version,
                InputMode = game.InputMode,
                DetectionReview = game.DetectionReview,
                AnnouncementCount = game.AnnouncementCount,
                X01 = settings is X01Settings x01 ? new X01SettingsDto { StartScore = x01.StartScore, OutMode = x01.OutMode, LegsToWin = x01.LegsToWin } : null,
                Cricket = settings is CricketSettings cricket ? new CricketSettingsDto { LegsToWin = cricket.LegsToWin } : null,
                SegmentTraining = settings is SegmentTrainingSettings segment
                    ? new SegmentTrainingSettingsDto { TargetSegment = segment.Target.Segment, TargetMultiplier = segment.Target.Multiplier, DartCount = segment.DartCount }
                    : null,
                Participants = participants.Select((p, i) => ToParticipantDto(p, i, state)).ToList(),
                CurrentLegNumber = state.CurrentLegNumber,
                CurrentParticipantId = state.CurrentParticipantId,
                DartsInCurrentTurn = state.DartsInCurrentTurn,
                Suggestions = state.Suggestions.Select(s => s.ToString()).ToList(),
                WinnerParticipantId = endedEarly ? game.WinnerParticipantId : state.WinnerParticipantId,
                CanUndo = !endedEarly && state.CanUndo,
                CanRedo = !endedEarly && state.CanRedo,
                IsBotTurn = participants.FirstOrDefault(p => p.Id == state.CurrentParticipantId)?.Type == ParticipantTypeEnum.Bot,
                Legs = state.Legs.Select(l => new LegDto
                {
                    LegNumber = l.LegNumber,
                    StarterParticipantId = l.StarterParticipantId,
                    WinnerParticipantId = l.WinnerParticipantId,
                    Turns = l.Turns.Select(t => new TurnDto
                    {
                        ParticipantId = t.ParticipantId,
                        TurnNumber = t.TurnNumber,
                        Darts = t.Darts.Select(d => ToDto(d.Dart)).ToList(),
                        Points = t.Points,
                        IsBust = t.IsBust,
                        IsComplete = t.IsComplete
                    }).ToList()
                }).ToList(),
                StartedAt = game.CreatedAt,
                FinishedAt = game.FinishedAt
            };
        }

        private static ParticipantStateDto ToParticipantDto(GameParticipantEntity participant, int index, GameState state)
        {
            var dto = new ParticipantStateDto
            {
                Id = participant.Id,
                Name = NameOf(participant),
                Type = participant.Type,
                UserId = participant.UserId,
                BotLevel = participant.BotLevel,
                BotKey = participant.BotKey,
                LegsWon = state.LegsWon.GetValueOrDefault(participant.Id),
                IsFinished = state.FinishedInCurrentLeg.Contains(participant.Id)
            };

            switch (state.CurrentLeg)
            {
                case X01LegState x01:
                    dto.Remaining = x01.GetRemaining(index);
                    break;

                case CricketLegState cricket:
                    dto.Score = cricket.GetPoints(index);
                    dto.CricketMarks = CricketLegState.Targets.ToDictionary(
                        t => t == Dart.BullSegment ? "Bull" : t.ToString(),
                        t => cricket.GetMarks(index, t));
                    break;

                case AroundTheClockLegState clock:
                    dto.Target = clock.GetTarget(index) == Dart.BullSegment ? "Bull" : clock.GetTarget(index).ToString();
                    dto.Progress = clock.GetProgress(index);
                    break;

                case Bobs27LegState bobs:
                    dto.Score = bobs.GetScore(index);
                    dto.Target = bobs.GetTarget(index).ToString();
                    dto.Progress = bobs.GetProgress(index);
                    break;

                case SegmentTrainingLegState segment:
                    dto.Score = segment.GetHits(index);
                    dto.DartsRemaining = segment.GetDartsRemaining(index);
                    dto.HitRate = segment.GetHitRate(index);
                    break;
            }

            return dto;
        }

        private static DartDto ToDto(Dart dart) => new()
        {
            Segment = dart.Segment,
            Multiplier = dart.Multiplier,
            Label = dart.ToString(),
            Score = dart.Score
        };
    }
}
