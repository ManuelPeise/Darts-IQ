using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Game;
using Shared.Enums;

namespace Logic.Game.Engine
{
    public sealed class ThrowEngine : IThrowEngine
    {
        public GameState Replay(GameSetup setup, ThrowLog log) => GameReplayer.Build(setup, log);

        public ThrowResult Submit(GameSetup setup, ThrowLog log, ThrowCommand command)
        {
            var state = Replay(setup, log);

            // Idempotenz zuerst: eine wiederholte Anfrage trägt eine veraltete Version, ist aber kein Konflikt.
            var existing = log.Darts.FirstOrDefault(d => d.ThrowId == command.ThrowId);
            if (existing != null)
            {
                return ThrowResult.Duplicate(log, state, existing);
            }

            if (command.ExpectedVersion != log.Version)
            {
                return ThrowResult.Conflict(log, state);
            }

            if (state.IsFinished)
            {
                return ThrowResult.Rejected(ThrowRejectReasonEnum.GameFinished, log, state);
            }

            var dart = new Dart(command.Segment, command.Multiplier);
            if (!dart.IsValid)
            {
                return ThrowResult.Rejected(ThrowRejectReasonEnum.InvalidDart, log, state);
            }

            if (setup.Participants.All(p => p.Id != command.ParticipantId))
            {
                return ThrowResult.Rejected(ThrowRejectReasonEnum.UnknownParticipant, log, state);
            }

            if (command.ParticipantId != state.CurrentParticipantId)
            {
                return ThrowResult.Rejected(ThrowRejectReasonEnum.NotYourTurn, log, state);
            }

            var recorded = new RecordedDart(
                command.ThrowId,
                log.NextSequence,
                command.ParticipantId,
                dart,
                StartsTurn: state.DartsInCurrentTurn == 0);

            var newLog = new ThrowLog([.. log.Darts, recorded], log.Version + 1);
            return ThrowResult.Accepted(newLog, Replay(setup, newLog), recorded);
        }

        public ThrowResult Undo(GameSetup setup, ThrowLog log, UndoCommand command)
        {
            var state = Replay(setup, log);

            if (command.ExpectedVersion != log.Version)
            {
                return ThrowResult.Conflict(log, state);
            }

            var target = log.Darts.Where(d => !d.IsRevoked).MaxBy(d => d.Sequence);
            if (target == null)
            {
                return ThrowResult.Rejected(ThrowRejectReasonEnum.NothingToUndo, log, state);
            }

            if (target.Sequence <= log.LockedThroughSequence)
            {
                return ThrowResult.Rejected(ThrowRejectReasonEnum.TurnLocked, log, state);
            }

            var newVersion = log.Version + 1;
            var revoked = target with { RevokedAtVersion = newVersion };
            var newLog = new ThrowLog(Replace(log.Darts, target, revoked), newVersion);

            return ThrowResult.Accepted(newLog, Replay(setup, newLog), revoked);
        }

        public ThrowResult Redo(GameSetup setup, ThrowLog log, RedoCommand command)
        {
            var state = Replay(setup, log);

            if (command.ExpectedVersion != log.Version)
            {
                return ThrowResult.Conflict(log, state);
            }

            var target = FindRedoCandidate(log);
            if (target == null)
            {
                return ThrowResult.Rejected(ThrowRejectReasonEnum.NothingToRedo, log, state);
            }

            var newVersion = log.Version + 1;
            var restored = target with { RevokedAtVersion = null };
            var newLog = new ThrowLog(Replace(log.Darts, target, restored), newVersion);

            return ThrowResult.Accepted(newLog, Replay(setup, newLog), restored);
        }

        /// <summary>
        /// Zuletzt zurückgenommener Dart – aber nur, wenn seitdem kein neuer Dart geworfen wurde
        /// (seine Sequence liegt dann über dem letzten gültigen Dart).
        /// </summary>
        internal static RecordedDart? FindRedoCandidate(ThrowLog log)
        {
            var candidate = log.Darts.Where(d => d.IsRevoked).MaxBy(d => d.RevokedAtVersion);
            return candidate != null && candidate.Sequence > log.LastActiveSequence ? candidate : null;
        }

        private static IReadOnlyList<RecordedDart> Replace(IReadOnlyList<RecordedDart> darts, RecordedDart oldDart, RecordedDart newDart)
            => darts.Select(d => ReferenceEquals(d, oldDart) ? newDart : d).ToList();
    }
}
