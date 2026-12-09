using Logic.Online;
using Shared.Enums;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Online;
using Shared.Models.Entities.User;
using Shared.Models.External.Game;
using Shared.Models.External.Online;
using Shared.Models.Internal;
using Shared.Models.Internal.Game;
using Shared.Models.Internal.Online;
using Tests.Unit.TestHelpers;

namespace Tests.Unit.Online
{
    public class OnlineMatchLogicTests
    {
        private const long HostId = 1;
        private const long GuestId = 2;
        private const long OtherId = 3;
        private const long MatchId = 50;
        private const long GameId = 500;

        private static readonly DateTimeOffset Start = new(2026, 12, 9, 20, 0, 0, TimeSpan.Zero);

        private readonly FakeUnitOfWork _uow = new();
        private readonly IGameLogic _gameLogic = Substitute.For<IGameLogic>();
        private readonly IGameStateProvider _stateProvider = Substitute.For<IGameStateProvider>();
        private readonly FixedTimeProvider _time = new(Start);
        private readonly IGameNotifier _notifier = Substitute.For<IGameNotifier>();
        private readonly OnlineMatchLogic _sut;
        private OnlineGameSetup? _createdGame;

        public OnlineMatchLogicTests()
        {
            _sut = new OnlineMatchLogic(_uow.UnitOfWork, _gameLogic, _stateProvider, new SeededRandomProvider(1), _time, _notifier);

            foreach (var (id, name) in new[] { (HostId, "host"), (GuestId, "guest"), (OtherId, "other") })
            {
                var user = User(id, name);
                _uow.Users.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(user);
                _uow.Users.GetByUsernameAsync(name, Arg.Any<CancellationToken>()).Returns(user);
            }

            _uow.OnlineMatches.GetOpenHostedByAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<OnlineMatchEntity>());
            _gameLogic.CreateOnlineGameAsync(Arg.Do<OnlineGameSetup>(s => _createdGame = s), Arg.Any<CancellationToken>())
                .Returns(new GameStateDto { GameId = GameId });
        }

        private static UserEntity User(long id, string name)
        {
            var user = TestUsers.Create(id: id);
            user.Username = name;
            return user;
        }

        private static CreateOnlineMatchRequest X01Request(string? invite = null, bool isPublic = false, OnlineStarterEnum starter = OnlineStarterEnum.Host) => new()
        {
            Mode = GameModeEnum.X01,
            X01 = new X01SettingsDto { StartScore = 501, OutMode = X01OutModeEnum.Double, LegsToWin = 3 },
            InviteUsername = invite,
            IsPublic = isPublic,
            Starter = starter
        };

        /// <summary>Offenes Spiel des Hosts mit optionaler Einladung an <see cref="GuestId"/>.</summary>
        private OnlineMatchEntity GivenOpenMatch(bool isPublic = true, bool invite = false, DateTime? inviteExpires = null, OnlineStarterEnum starter = OnlineStarterEnum.Host)
        {
            var host = User(HostId, "host");
            var match = new OnlineMatchEntity
            {
                Id = MatchId,
                HostUserId = HostId,
                HostUser = host,
                Mode = GameModeEnum.X01,
                SettingsJson = """{"X01":{"StartScore":301,"OutMode":1,"LegsToWin":3},"Cricket":null}""",
                IsPublic = isPublic,
                Starter = starter,
                MaxPlayers = 2
            };
            match.Players.Add(new OnlineMatchPlayerEntity { MatchId = MatchId, UserId = HostId, User = host, Order = 0 });

            if (invite)
            {
                var invitation = new GameInvitationEntity
                {
                    Id = 70,
                    MatchId = MatchId,
                    Match = match,
                    FromUserId = HostId,
                    FromUser = host,
                    ToUserId = GuestId,
                    ToUser = User(GuestId, "guest"),
                    ExpiresAt = inviteExpires ?? Start.UtcDateTime.AddMinutes(10)
                };
                match.Invitations.Add(invitation);
                _uow.GameInvitations.GetWithDetailsAsync(70, Arg.Any<CancellationToken>()).Returns(invitation);
            }

            _uow.OnlineMatches.GetWithDetailsAsync(MatchId, Arg.Any<CancellationToken>()).Returns(match);
            return match;
        }

        // ---------------- Ausschreiben

        [Fact]
        public async Task Create_WithInvite_AddsHostAndPendingInvitation()
        {
            OnlineMatchEntity? added = null;
            await _uow.OnlineMatches.AddAsync(Arg.Do<OnlineMatchEntity>(m => added = m), Arg.Any<CancellationToken>());

            var dto = await _sut.CreateAsync(HostId, X01Request(invite: "guest"));

            Assert.NotNull(added);
            Assert.Equal(OnlineMatchStatusEnum.Open, dto.Status);
            Assert.Equal(new long[] { HostId }, dto.Players.Select(p => p.UserId));
            var invitation = Assert.Single(added!.Invitations);
            Assert.Equal(GuestId, invitation.ToUserId);
            Assert.Equal(Start.UtcDateTime + OnlineMatchLogic.InvitationLifetime, invitation.ExpiresAt);
            Assert.Equal("guest", Assert.Single(dto.InvitedPlayers).Username);
            _gameLogic.Received(1).ValidateOnlineSettings(Arg.Is(GameModeEnum.X01), Arg.Any<X01SettingsDto?>(), Arg.Is<CricketSettingsDto?>(c => c == null));
        }

        [Fact]
        public async Task Create_NeitherPublicNorInvite_ThrowsInvalidSetup()
        {
            var ex = await Assert.ThrowsAsync<OnlineException>(() => _sut.CreateAsync(HostId, X01Request()));
            Assert.Equal(OnlineErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }

        [Fact]
        public async Task Create_InviteSelfOrUnknown_IsRejected()
        {
            var self = await Assert.ThrowsAsync<OnlineException>(() => _sut.CreateAsync(HostId, X01Request(invite: "host")));
            var unknown = await Assert.ThrowsAsync<OnlineException>(() => _sut.CreateAsync(HostId, X01Request(invite: "nobody")));

            Assert.Equal(OnlineErrorTypeEnum.InvalidSetup, self.ErrorType);
            Assert.Equal(OnlineErrorTypeEnum.UserNotFound, unknown.ErrorType);
        }

        [Fact]
        public async Task Create_TooManyOpenMatches_ThrowsInvalidSetup()
        {
            _uow.OnlineMatches.GetOpenHostedByAsync(HostId, Arg.Any<CancellationToken>())
                .Returns(Enumerable.Range(0, OnlineMatchLogic.MaxOpenMatchesPerHost).Select(_ => new OnlineMatchEntity()).ToList());

            var ex = await Assert.ThrowsAsync<OnlineException>(() => _sut.CreateAsync(HostId, X01Request(isPublic: true)));
            Assert.Equal(OnlineErrorTypeEnum.InvalidSetup, ex.ErrorType);
        }

        // ---------------- Beitreten / Start

        [Fact]
        public async Task Join_PublicMatch_StartsGameWithHostFirst()
        {
            var match = GivenOpenMatch();

            var dto = await _sut.JoinAsync(GuestId, MatchId);

            Assert.Equal(OnlineMatchStatusEnum.Started, dto.Status);
            Assert.Equal(GameId, dto.GameId);
            Assert.Equal(GameId, match.GameId);
            Assert.NotNull(_createdGame);
            Assert.Equal(new long[] { HostId, GuestId }, _createdGame!.UserIdsInOrder);
            Assert.Equal(0, _createdGame.StartingParticipantIndex);
            Assert.Equal(301, _createdGame.X01!.StartScore);
            await _uow.UnitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
            await _notifier.Received(1).OnlineChangedAsync(
                Arg.Is<IEnumerable<long>>(ids => ids.OrderBy(i => i).SequenceEqual(new[] { HostId, GuestId })),
                MatchId, GameId, Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Create_WithInvite_NotifiesInvitee()
        {
            await _sut.CreateAsync(HostId, X01Request(invite: "guest"));

            await _notifier.Received(1).OnlineChangedAsync(
                Arg.Is<IEnumerable<long>>(ids => ids.SequenceEqual(new[] { GuestId })),
                Arg.Any<long?>(), Arg.Any<long?>(), Arg.Any<CancellationToken>());
        }

        [Theory]
        [InlineData(OnlineStarterEnum.Host, 0)]
        [InlineData(OnlineStarterEnum.Opponent, 1)]
        public async Task Join_StarterRule_DecidesStartingPlayer(OnlineStarterEnum starter, int expectedIndex)
        {
            GivenOpenMatch(starter: starter);

            await _sut.JoinAsync(GuestId, MatchId);

            Assert.Equal(expectedIndex, _createdGame!.StartingParticipantIndex);
        }

        [Fact]
        public async Task Join_OwnMatch_ThrowsNotAllowed()
        {
            GivenOpenMatch();

            var ex = await Assert.ThrowsAsync<OnlineException>(() => _sut.JoinAsync(HostId, MatchId));
            Assert.Equal(OnlineErrorTypeEnum.NotAllowed, ex.ErrorType);
        }

        [Fact]
        public async Task Join_StartedMatch_ThrowsMatchNotOpen()
        {
            var match = GivenOpenMatch();
            match.Status = OnlineMatchStatusEnum.Started;

            var ex = await Assert.ThrowsAsync<OnlineException>(() => _sut.JoinAsync(OtherId, MatchId));
            Assert.Equal(OnlineErrorTypeEnum.MatchNotOpen, ex.ErrorType);
        }

        [Fact]
        public async Task Join_PrivateMatchWithoutInvitation_ThrowsNotFound()
        {
            GivenOpenMatch(isPublic: false, invite: true);

            var ex = await Assert.ThrowsAsync<OnlineException>(() => _sut.JoinAsync(OtherId, MatchId));
            Assert.Equal(OnlineErrorTypeEnum.MatchNotFound, ex.ErrorType);
        }

        [Fact]
        public async Task Join_SomeoneWasFaster_RollsBackAndThrowsMatchNotOpen()
        {
            GivenOpenMatch();
            _uow.UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
                .Returns<int>(_ => throw new ConcurrencyConflictException("conflict", new Exception()));

            var ex = await Assert.ThrowsAsync<OnlineException>(() => _sut.JoinAsync(GuestId, MatchId));

            Assert.Equal(OnlineErrorTypeEnum.MatchNotOpen, ex.ErrorType);
            await _uow.UnitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
            await _gameLogic.DidNotReceive().CreateOnlineGameAsync(Arg.Any<OnlineGameSetup>(), Arg.Any<CancellationToken>());
        }

        // ---------------- Einladungen

        [Fact]
        public async Task AcceptInvitation_StartsGameAndMarksAccepted()
        {
            var match = GivenOpenMatch(isPublic: false, invite: true);

            var dto = await _sut.AcceptInvitationAsync(GuestId, 70);

            Assert.Equal(GameId, dto.GameId);
            Assert.Equal(InvitationStatusEnum.Accepted, match.Invitations.Single().Status);
            Assert.Equal(Start.UtcDateTime, match.Invitations.Single().RespondedAt);
        }

        [Fact]
        public async Task AcceptInvitation_Expired_ThrowsMatchNotOpen()
        {
            GivenOpenMatch(isPublic: false, invite: true, inviteExpires: Start.UtcDateTime.AddMinutes(-1));

            var ex = await Assert.ThrowsAsync<OnlineException>(() => _sut.AcceptInvitationAsync(GuestId, 70));
            Assert.Equal(OnlineErrorTypeEnum.MatchNotOpen, ex.ErrorType);
        }

        [Fact]
        public async Task AcceptInvitation_OfSomeoneElse_ThrowsNotFound()
        {
            GivenOpenMatch(isPublic: false, invite: true);

            var ex = await Assert.ThrowsAsync<OnlineException>(() => _sut.AcceptInvitationAsync(OtherId, 70));
            Assert.Equal(OnlineErrorTypeEnum.InvitationNotFound, ex.ErrorType);
        }

        [Fact]
        public async Task Join_PublicMatchByStranger_CancelsPendingInvitation()
        {
            var match = GivenOpenMatch(isPublic: true, invite: true);

            await _sut.JoinAsync(OtherId, MatchId);

            Assert.Equal(InvitationStatusEnum.Cancelled, match.Invitations.Single().Status);
        }

        [Fact]
        public async Task DeclineInvitation_SetsDeclined()
        {
            var match = GivenOpenMatch(isPublic: false, invite: true);

            await _sut.DeclineInvitationAsync(GuestId, 70);

            Assert.Equal(InvitationStatusEnum.Declined, match.Invitations.Single().Status);
            Assert.Equal(OnlineMatchStatusEnum.Open, match.Status);
        }

        // ---------------- Abbrechen

        [Fact]
        public async Task Cancel_ByHost_CancelsMatchAndInvitations()
        {
            var match = GivenOpenMatch(invite: true);

            await _sut.CancelAsync(HostId, MatchId);

            Assert.Equal(OnlineMatchStatusEnum.Cancelled, match.Status);
            Assert.Equal(InvitationStatusEnum.Cancelled, match.Invitations.Single().Status);
        }

        [Fact]
        public async Task Cancel_ByOtherUser_ThrowsNotFound()
        {
            GivenOpenMatch();

            var ex = await Assert.ThrowsAsync<OnlineException>(() => _sut.CancelAsync(GuestId, MatchId));
            Assert.Equal(OnlineErrorTypeEnum.MatchNotFound, ex.ErrorType);
        }

        [Fact]
        public async Task GetMatch_PrivateMatchForStranger_ThrowsNotFound()
        {
            GivenOpenMatch(isPublic: false, invite: true);

            await Assert.ThrowsAsync<OnlineException>(() => _sut.GetMatchAsync(OtherId, MatchId));
            var forInvitee = await _sut.GetMatchAsync(GuestId, MatchId);
            Assert.Empty(forInvitee.InvitedPlayers); // Einladungsliste nur für den Gastgeber
        }
    }
}
