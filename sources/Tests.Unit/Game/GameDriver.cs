using Logic.Game.Engine;
using Shared.Models.Internal.Game;
using Logic.Game.Modes;
using Shared.Enums;

namespace Tests.Unit.Game
{
    /// <summary>Hilfsklasse für Tests: hält Setup + Log und wirft jeweils für den Spieler am Zug.</summary>
    public sealed class GameDriver
    {
        public const long Alice = 1;
        public const long Bob = 2;

        public ThrowEngine Engine { get; } = new();
        public GameSetup Setup { get; }
        public ThrowLog Log { get; private set; } = ThrowLog.Empty;
        public GameState State { get; private set; }

        public GameDriver(GameSettings settings, int players = 2, int startingIndex = 0)
        {
            var participants = new[] { new ParticipantInfo(Alice, "Alice"), new ParticipantInfo(Bob, "Bob"), new ParticipantInfo(3, "Carol") }
                .Take(players)
                .ToList();
            Setup = new GameSetup(settings, participants, startingIndex);
            State = Engine.Replay(Setup, Log);
        }

        public static GameDriver X01(
            int startScore = 501,
            X01OutModeEnum outMode = X01OutModeEnum.Double,
            int legsToWin = 3,
            int players = 2,
            int startingIndex = 0)
            => new(new X01Settings { StartScore = startScore, OutMode = outMode, LegsToWin = legsToWin }, players, startingIndex);

        public X01LegState X01Leg => (X01LegState)State.CurrentLeg;

        public int Remaining(long participantId)
            => X01Leg.RemainingScores[Setup.Participants.ToList().FindIndex(p => p.Id == participantId)];

        /// <summary>Wirft einen Dart für den Spieler am Zug, z. B. "T20".</summary>
        public ThrowResult Throw(string dart) => Throw(Dart.Parse(dart));

        public ThrowResult Throw(Dart dart, Guid? throwId = null, long? participantId = null, long? expectedVersion = null)
            => Apply(Engine.Submit(Setup, Log, new ThrowCommand(
                throwId ?? Guid.NewGuid(),
                participantId ?? State.CurrentParticipantId ?? Alice,
                expectedVersion ?? Log.Version,
                dart.Segment,
                dart.Multiplier)));

        /// <summary>Wirft mehrere Darts nacheinander, z. B. "T20 T20 T20". Alle müssen akzeptiert werden.</summary>
        public void Throws(string darts)
        {
            foreach (var dart in darts.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var result = Throw(dart);
                Assert.True(result.IsAccepted, $"Dart {dart} wurde nicht akzeptiert: {result.Status} {result.RejectReason}");
            }
        }

        public ThrowResult Undo(long? expectedVersion = null)
            => Apply(Engine.Undo(Setup, Log, new UndoCommand(expectedVersion ?? Log.Version)));

        public ThrowResult Redo(long? expectedVersion = null)
            => Apply(Engine.Redo(Setup, Log, new RedoCommand(expectedVersion ?? Log.Version)));

        private ThrowResult Apply(ThrowResult result)
        {
            Log = result.Log;
            State = result.State;
            return result;
        }
    }
}
