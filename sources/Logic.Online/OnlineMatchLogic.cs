using System.Text.Json;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Logic.Online;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Online;
using Shared.Models.External.Game;
using Shared.Models.External.Online;
using Shared.Models.Internal;
using Shared.Models.Internal.Game;
using Shared.Models.Internal.Online;

namespace Logic.Online
{
    public class OnlineMatchLogic : IOnlineMatchLogic
    {
        /// <summary>Gültigkeit einer Einladung.</summary>
        public static readonly TimeSpan InvitationLifetime = TimeSpan.FromMinutes(15);

        /// <summary>Höchstens so viele offene, selbst ausgeschriebene Spiele gleichzeitig.</summary>
        public const int MaxOpenMatchesPerHost = 5;

        private const int LobbySize = 50;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IGameLogic _gameLogic;
        private readonly IGameStateProvider _stateProvider;
        private readonly IRandomProvider _random;
        private readonly TimeProvider _time;
        private readonly IGameNotifier _notifier;

        public OnlineMatchLogic(
            IUnitOfWork unitOfWork,
            IGameLogic gameLogic,
            IGameStateProvider stateProvider,
            IRandomProvider random,
            TimeProvider time,
            IGameNotifier notifier)
        {
            _unitOfWork = unitOfWork;
            _gameLogic = gameLogic;
            _stateProvider = stateProvider;
            _random = random;
            _time = time;
            _notifier = notifier;
        }

        private DateTime Now => _time.GetUtcNow().UtcDateTime;

        // ------------------------------------------------------------------ Ausschreiben

        public async Task<OnlineMatchDto> CreateAsync(long userId, CreateOnlineMatchRequest request, CancellationToken ct = default)
        {
            _gameLogic.ValidateOnlineSettings(request.Mode, request.X01, request.Cricket);

            var inviteName = request.InviteUsername?.Trim();
            if (!request.IsPublic && string.IsNullOrEmpty(inviteName))
            {
                throw new OnlineException(OnlineErrorTypeEnum.InvalidSetup, "Lade einen Spieler ein oder stelle das Spiel in die Lobby.");
            }

            if ((await _unitOfWork.OnlineMatches.GetOpenHostedByAsync(userId, ct)).Count >= MaxOpenMatchesPerHost)
            {
                throw new OnlineException(OnlineErrorTypeEnum.InvalidSetup, $"Du hast bereits {MaxOpenMatchesPerHost} offene Spiele. Brich eines ab oder warte, bis es startet.");
            }

            var host = await _unitOfWork.Users.GetByIdAsync(userId, ct)
                       ?? throw new OnlineException(OnlineErrorTypeEnum.UserNotFound, "Benutzer nicht gefunden.");

            var match = new OnlineMatchEntity
            {
                HostUserId = userId,
                HostUser = host,
                Mode = request.Mode,
                SettingsJson = JsonSerializer.Serialize(new MatchSettings(request.X01, request.Cricket)),
                IsPublic = request.IsPublic,
                Starter = request.Starter,
                Status = OnlineMatchStatusEnum.Open,
                MaxPlayers = 2
            };
            match.Players.Add(new OnlineMatchPlayerEntity { UserId = userId, User = host, Order = 0 });

            if (!string.IsNullOrEmpty(inviteName))
            {
                var invitee = await _unitOfWork.Users.GetByUsernameAsync(inviteName, ct);
                if (invitee == null || !invitee.IsActive || !invitee.IsActivated)
                {
                    throw new OnlineException(OnlineErrorTypeEnum.UserNotFound, $"Spieler \"{inviteName}\" wurde nicht gefunden.");
                }

                if (invitee.Id == userId)
                {
                    throw new OnlineException(OnlineErrorTypeEnum.InvalidSetup, "Du kannst dich nicht selbst einladen.");
                }

                match.Invitations.Add(new GameInvitationEntity
                {
                    FromUserId = userId,
                    FromUser = host,
                    ToUserId = invitee.Id,
                    ToUser = invitee,
                    Status = InvitationStatusEnum.Pending,
                    ExpiresAt = Now.Add(InvitationLifetime)
                });
            }

            await _unitOfWork.OnlineMatches.AddAsync(match, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            await NotifyAsync(match.Invitations.Select(i => i.ToUserId), match, ct);
            return ToDto(match, userId);
        }

        // ------------------------------------------------------------------ Lesen

        public async Task<OnlineOverviewDto> GetOverviewAsync(long userId, CancellationToken ct = default)
        {
            var waiting = await _unitOfWork.OnlineMatches.GetOpenHostedByAsync(userId, ct);
            var invitations = await _unitOfWork.GameInvitations.GetPendingForUserAsync(userId, Now, ct);
            var games = await _unitOfWork.Games.GetActiveOnlineForUserAsync(userId, ct);

            return new OnlineOverviewDto
            {
                WaitingMatches = waiting.Select(m => ToDto(m, userId)).ToList(),
                Invitations = invitations.Select(ToDto).ToList(),
                ActiveGames = games.Select(g =>
                {
                    var state = _stateProvider.Replay(g);
                    var current = g.Participants.FirstOrDefault(p => p.Id == state.CurrentParticipantId);
                    return new OnlineActiveGameDto
                    {
                        GameId = g.Id,
                        Mode = g.Mode,
                        Participants = g.Participants.OrderBy(p => p.Order).Select(p => p.User?.Username ?? "?").ToList(),
                        IsMyTurn = current?.UserId == userId,
                        StartedAt = g.CreatedAt
                    };
                }).ToList()
            };
        }

        public async Task<IReadOnlyList<OnlineMatchDto>> GetLobbyAsync(long userId, CancellationToken ct = default)
            => (await _unitOfWork.OnlineMatches.GetOpenPublicAsync(userId, LobbySize, ct))
                .Select(m => ToDto(m, userId))
                .ToList();

        public async Task<OnlineMatchDto> GetMatchAsync(long userId, long matchId, CancellationToken ct = default)
        {
            var match = await LoadMatchAsync(matchId, ct);

            var visible = match.Players.Any(p => p.UserId == userId)
                          || match.Invitations.Any(i => i.ToUserId == userId)
                          || (match.IsPublic && match.Status == OnlineMatchStatusEnum.Open);

            return visible ? ToDto(match, userId) : throw MatchNotFound();
        }

        // ------------------------------------------------------------------ Beitreten

        public async Task<OnlineMatchDto> JoinAsync(long userId, long matchId, CancellationToken ct = default)
        {
            var match = await LoadMatchAsync(matchId, ct);

            if (!match.IsPublic && !match.Invitations.Any(i => i.ToUserId == userId && i.IsPendingAt(Now)))
            {
                throw MatchNotFound();
            }

            return await AddPlayerAsync(match, userId, ct);
        }

        public async Task<OnlineMatchDto> AcceptInvitationAsync(long userId, long invitationId, CancellationToken ct = default)
        {
            var invitation = await LoadInvitationAsync(userId, invitationId, ct);

            if (!invitation.IsPendingAt(Now))
            {
                throw new OnlineException(OnlineErrorTypeEnum.MatchNotOpen, "Die Einladung ist nicht mehr gültig.");
            }

            invitation.Status = InvitationStatusEnum.Accepted;
            invitation.RespondedAt = Now;

            return await AddPlayerAsync(invitation.Match, userId, ct);
        }

        public async Task DeclineInvitationAsync(long userId, long invitationId, CancellationToken ct = default)
        {
            var invitation = await LoadInvitationAsync(userId, invitationId, ct);

            if (invitation.Status != InvitationStatusEnum.Pending)
            {
                return;
            }

            invitation.Status = InvitationStatusEnum.Declined;
            invitation.RespondedAt = Now;
            await _unitOfWork.SaveChangesAsync(ct);

            await NotifyAsync([invitation.Match.HostUserId], invitation.Match, ct);
        }

        public async Task CancelAsync(long userId, long matchId, CancellationToken ct = default)
        {
            var match = await LoadMatchAsync(matchId, ct);

            if (match.HostUserId != userId)
            {
                throw MatchNotFound();
            }

            if (match.Status != OnlineMatchStatusEnum.Open)
            {
                throw new OnlineException(OnlineErrorTypeEnum.MatchNotOpen, "Das Spiel hat bereits begonnen.");
            }

            match.Status = OnlineMatchStatusEnum.Cancelled;
            match.Version++;
            CancelPendingInvitations(match);

            try
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                throw new OnlineException(OnlineErrorTypeEnum.MatchNotOpen, "Gerade ist jemand beigetreten – das Spiel startet.");
            }

            await NotifyAsync(match.Invitations.Select(i => i.ToUserId), match, ct);
        }

        // ------------------------------------------------------------------ Kern

        /// <summary>
        /// Platz belegen; ist das Spiel damit voll, wird es gestartet. Alles in einer Transaktion:
        /// der Concurrency-Token (Version) verhindert, dass zwei Spieler denselben letzten Platz bekommen.
        /// </summary>
        private async Task<OnlineMatchDto> AddPlayerAsync(OnlineMatchEntity match, long userId, CancellationToken ct)
        {
            if (match.Status != OnlineMatchStatusEnum.Open || match.Players.Count >= match.MaxPlayers)
            {
                throw new OnlineException(OnlineErrorTypeEnum.MatchNotOpen, "Das Spiel ist nicht mehr offen.");
            }

            if (match.Players.Any(p => p.UserId == userId))
            {
                throw new OnlineException(OnlineErrorTypeEnum.NotAllowed, "Du bist bereits in diesem Spiel.");
            }

            var user = await _unitOfWork.Users.GetByIdAsync(userId, ct)
                       ?? throw new OnlineException(OnlineErrorTypeEnum.UserNotFound, "Benutzer nicht gefunden.");

            match.Players.Add(new OnlineMatchPlayerEntity { MatchId = match.Id, UserId = userId, User = user, Order = match.Players.Count });
            match.Version++;
            var full = match.Players.Count >= match.MaxPlayers;
            if (full)
            {
                match.Status = OnlineMatchStatusEnum.Started;
                CancelPendingInvitations(match);
            }

            await _unitOfWork.BeginTransactionAsync(ct);
            try
            {
                await _unitOfWork.SaveChangesAsync(ct);

                if (full)
                {
                    var settings = JsonSerializer.Deserialize<MatchSettings>(match.SettingsJson) ?? new MatchSettings(null, null);
                    var players = match.Players.OrderBy(p => p.Order).Select(p => p.UserId).ToList();
                    var starter = match.Starter switch
                    {
                        OnlineStarterEnum.Host => 0,
                        OnlineStarterEnum.Opponent => 1,
                        _ => _random.Next(players.Count)
                    };

                    var game = await _gameLogic.CreateOnlineGameAsync(
                        new OnlineGameSetup(match.HostUserId, match.Mode, settings.X01, settings.Cricket, players, starter), ct);

                    match.GameId = game.GameId;
                    await _unitOfWork.SaveChangesAsync(ct);
                }

                await _unitOfWork.CommitTransactionAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                throw new OnlineException(OnlineErrorTypeEnum.MatchNotOpen, "Jemand war schneller – das Spiel ist nicht mehr offen.");
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                throw;
            }

            // Gastgeber, Mitspieler und Eingeladene (deren Einladung jetzt verfallen ist) informieren.
            await NotifyAsync(match.Players.Select(p => p.UserId).Concat(match.Invitations.Select(i => i.ToUserId)), match, ct);
            return ToDto(match, userId);
        }

        private void CancelPendingInvitations(OnlineMatchEntity match)
        {
            foreach (var invitation in match.Invitations.Where(i => i.Status == InvitationStatusEnum.Pending))
            {
                invitation.Status = InvitationStatusEnum.Cancelled;
                invitation.RespondedAt = Now;
            }
        }

        private async Task<OnlineMatchEntity> LoadMatchAsync(long matchId, CancellationToken ct)
            => await _unitOfWork.OnlineMatches.GetWithDetailsAsync(matchId, ct) ?? throw MatchNotFound();

        private async Task<GameInvitationEntity> LoadInvitationAsync(long userId, long invitationId, CancellationToken ct)
        {
            var invitation = await _unitOfWork.GameInvitations.GetWithDetailsAsync(invitationId, ct);

            // 404 statt 403: fremde Einladungen werden nicht verraten.
            return invitation != null && invitation.ToUserId == userId
                ? invitation
                : throw new OnlineException(OnlineErrorTypeEnum.InvitationNotFound, "Einladung nicht gefunden.");
        }

        private async Task NotifyAsync(IEnumerable<long> userIds, OnlineMatchEntity match, CancellationToken ct)
        {
            try
            {
                await _notifier.OnlineChangedAsync(userIds.Distinct().ToList(), match.Id, match.GameId, ct);
            }
            catch
            {
                // "best effort" – die Clients laden die Übersicht ohnehin beim Öffnen.
            }
        }

        private static OnlineException MatchNotFound() => new(OnlineErrorTypeEnum.MatchNotFound, "Spiel nicht gefunden.");

        // ------------------------------------------------------------------ Mapping

        private sealed record MatchSettings(X01SettingsDto? X01, CricketSettingsDto? Cricket);

        private OnlineMatchDto ToDto(OnlineMatchEntity match, long viewerUserId)
        {
            var settings = JsonSerializer.Deserialize<MatchSettings>(match.SettingsJson) ?? new MatchSettings(null, null);

            return new OnlineMatchDto
            {
                MatchId = match.Id,
                Mode = match.Mode,
                X01 = settings.X01,
                Cricket = settings.Cricket,
                IsPublic = match.IsPublic,
                Starter = match.Starter,
                Status = match.Status,
                MaxPlayers = match.MaxPlayers,
                Host = Player(match.HostUserId, match.HostUser?.Username),
                Players = match.Players.OrderBy(p => p.Order).Select(p => Player(p.UserId, p.User?.Username)).ToList(),
                InvitedPlayers = viewerUserId == match.HostUserId
                    ? match.Invitations.Where(i => i.IsPendingAt(Now)).Select(i => Player(i.ToUserId, i.ToUser?.Username)).ToList()
                    : [],
                GameId = match.GameId,
                CreatedAt = match.CreatedAt
            };
        }

        private static InvitationDto ToDto(GameInvitationEntity invitation)
        {
            var settings = JsonSerializer.Deserialize<MatchSettings>(invitation.Match.SettingsJson) ?? new MatchSettings(null, null);

            return new InvitationDto
            {
                InvitationId = invitation.Id,
                MatchId = invitation.MatchId,
                From = Player(invitation.FromUserId, invitation.FromUser?.Username),
                Mode = invitation.Match.Mode,
                X01 = settings.X01,
                Cricket = settings.Cricket,
                CreatedAt = invitation.CreatedAt,
                ExpiresAt = invitation.ExpiresAt
            };
        }

        private static OnlinePlayerDto Player(long userId, string? username) => new() { UserId = userId, Username = username ?? $"Spieler {userId}" };
    }
}
