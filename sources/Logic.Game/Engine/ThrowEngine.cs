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

            var newLog = log with { Darts = [.. log.Darts, recorded], Version = log.Version + 1 };
            return ThrowResult.Accepted(newLog, Replay(setup, newLog), recorded);
        }

        public TurnResult SetTurn(GameSetup setup, ThrowLog log, SetTurnCommand command)
        {
            TurnResult Reject(ThrowRejectReasonEnum reason) => new(ThrowResult.Rejected(reason, log, Replay(setup, log)), [], false, 0);

            if (command.Darts.Any(d => !d.Dart.IsValid))
            {
                return Reject(ThrowRejectReasonEnum.InvalidDart);
            }

            var current = log.ActiveDarts.Where(d => d.Sequence > command.AfterSequence).ToList();
            if (log.ConfirmedThroughSequence > command.AfterSequence || current.Any(d => d.ParticipantId != command.ParticipantId))
            {
                return Reject(ThrowRejectReasonEnum.TurnLocked);
            }

            // Vom Stand vor der Aufnahme aus Dart für Dart neu aufbauen.
            var before = log.Darts.Where(d => d.Sequence <= command.AfterSequence).ToList();
            var state = Replay(setup, log with { Darts = before });
            if (state.IsFinished)
            {
                return Reject(ThrowRejectReasonEnum.GameFinished);
            }

            if (state.CurrentParticipantId != command.ParticipantId)
            {
                return Reject(ThrowRejectReasonEnum.NotYourTurn);
            }

            var booked = new List<RecordedDart>();
            var nextSequence = log.NextSequence;
            var isComplete = false;
            var isWinPending = false;
            var unchanged = true;

            foreach (var dart in command.Darts)
            {
                if (isComplete)
                {
                    break; // überzählig
                }

                unchanged = unchanged && booked.Count < current.Count && current[booked.Count].Dart == dart.Dart;
                var recorded = unchanged
                    ? current[booked.Count]
                    : new RecordedDart(
                        // Zurückgenommene Darts behalten ihre Id, eine Korrektur braucht daher eine neue.
                        log.Darts.Any(d => d.ThrowId == dart.ThrowId) ? Guid.NewGuid() : dart.ThrowId,
                        nextSequence++,
                        command.ParticipantId,
                        dart.Dart,
                        StartsTurn: state.DartsInCurrentTurn == 0);

                var next = Replay(setup, log with { Darts = [.. before, .. booked, recorded] });
                if (next.IsFinished && !command.Confirm)
                {
                    isWinPending = true;
                    break;
                }

                booked.Add(recorded);
                state = next;
                isComplete = state.DartsInCurrentTurn == 0;
            }

            var missing = isComplete || isWinPending ? 0 : GameReplayer.DartsPerTurn - state.DartsInCurrentTurn;
            var newVersion = log.Version + 1;
            var kept = booked.Select(d => d.Sequence).ToHashSet();
            var known = log.Darts.Select(d => d.Sequence).ToHashSet();
            var darts = log.Darts
                .Select(d => d.Sequence > command.AfterSequence && !d.IsRevoked && !kept.Contains(d.Sequence) ? d with { RevokedAtVersion = newVersion } : d)
                .Concat(booked.Where(d => !known.Contains(d.Sequence)))
                .ToList();

            var confirmed = command.Confirm && isComplete ? darts.Max(d => d.Sequence) : log.ConfirmedThroughSequence;
            if (confirmed == log.ConfirmedThroughSequence && darts.SequenceEqual(log.Darts))
            {
                return new TurnResult(new ThrowResult(ThrowStatusEnum.Duplicate, null, log, Replay(setup, log)), booked, isWinPending, missing);
            }

            var newLog = new ThrowLog(darts, newVersion, confirmed);
            return new TurnResult(new ThrowResult(ThrowStatusEnum.Accepted, null, newLog, Replay(setup, newLog)), booked, isWinPending, missing);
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
            var newLog = log with { Darts = Replace(log.Darts, target, revoked), Version = newVersion };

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
            var newLog = log with { Darts = Replace(log.Darts, target, restored), Version = newVersion };

            return ThrowResult.Accepted(newLog, Replay(setup, newLog), restored);
        }

        /// <summary>
        /// Zuletzt zurückgenommener Dart – aber nur, wenn seitdem kein neuer Dart geworfen wurde
        /// (seine Sequence liegt dann über dem letzten gültigen Dart).
        /// </summary>
        internal static RecordedDart? FindRedoCandidate(ThrowLog log)
        {
            var candidate = log.Darts.Where(d => d.IsRevoked).MaxBy(d => d.RevokedAtVersion);
            return candidate != null && candidate.Sequence > log.LastActiveSequence && candidate.Sequence > log.ConfirmedThroughSequence ? candidate : null;
        }

        private static IReadOnlyList<RecordedDart> Replace(IReadOnlyList<RecordedDart> darts, RecordedDart oldDart, RecordedDart newDart)
            => darts.Select(d => ReferenceEquals(d, oldDart) ? newDart : d).ToList();
    }
}
