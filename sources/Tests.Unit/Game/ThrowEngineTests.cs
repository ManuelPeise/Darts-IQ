using Shared.Models.Internal.Game;
using Shared.Enums;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class ThrowEngineTests
    {
        // ---------- Validierung ----------

        [Fact]
        public void InvalidDart_IsRejected_LogUnchanged()
        {
            var game = X01();

            var result = game.Throw(new Dart(25, 3));

            Assert.Equal(ThrowRejectReasonEnum.InvalidDart, result.RejectReason);
            Assert.Empty(game.Log.Darts);
            Assert.Equal(0, game.Log.Version);
        }

        [Fact]
        public void WrongParticipant_IsRejected()
        {
            var game = X01();

            var result = game.Throw(Dart.T(20), participantId: Bob);

            Assert.Equal(ThrowRejectReasonEnum.NotYourTurn, result.RejectReason);
        }

        [Fact]
        public void UnknownParticipant_IsRejected()
        {
            var game = X01();

            var result = game.Throw(Dart.T(20), participantId: 99);

            Assert.Equal(ThrowRejectReasonEnum.UnknownParticipant, result.RejectReason);
        }

        // ---------- Idempotenz & Konflikte ----------

        [Fact]
        public void SameThrowIdTwice_IsDuplicate_CountedOnce()
        {
            var game = X01();
            var throwId = Guid.NewGuid();
            var versionBefore = game.Log.Version;

            game.Throw(Dart.T(20), throwId);
            var retry = game.Throw(Dart.T(20), throwId, expectedVersion: versionBefore);

            Assert.Equal(ThrowStatusEnum.Duplicate, retry.Status);
            Assert.Single(game.Log.Darts);
            Assert.Equal(441, game.Remaining(Alice));
            Assert.Equal(throwId, retry.Dart!.ThrowId);
        }

        [Fact]
        public void StaleVersion_IsConflict()
        {
            var game = X01();
            game.Throw("T20");

            var result = game.Throw(Dart.T(20), expectedVersion: 0);

            Assert.Equal(ThrowStatusEnum.Conflict, result.Status);
            Assert.Single(game.Log.Darts);
            Assert.Equal(1, result.State.Version);
        }

        [Fact]
        public void Version_IncreasesOnEveryChange_AndSequenceIsContinuous()
        {
            var game = X01();

            game.Throws("T20 T20");
            game.Undo();
            game.Throws("S5");

            Assert.Equal(4, game.Log.Version);
            Assert.Equal(new long[] { 1, 2, 3 }, game.Log.Darts.Select(d => d.Sequence));
        }

        // ---------- Undo / Redo ----------

        [Fact]
        public void Undo_WithinTurn_RestoresStateBeforeDart()
        {
            var game = X01();
            game.Throws("T20 T19");

            var result = game.Undo();

            Assert.True(result.IsAccepted);
            Assert.Equal(441, game.Remaining(Alice));
            Assert.Equal(Alice, game.State.CurrentParticipantId);
            Assert.Equal(1, game.State.DartsInCurrentTurn);
            Assert.True(game.Log.Darts[1].IsRevoked);
            Assert.Equal(2, game.Log.Darts.Count);   // nichts gelöscht
        }

        [Fact]
        public void Undo_LastDartOfCompletedTurn_AllowedUntilNextDart()
        {
            var game = X01();
            game.Throws("T20 T20 T19");                // Aufnahme komplett, Bob am Zug

            var result = game.Undo();

            Assert.True(result.IsAccepted);
            Assert.Equal(Alice, game.State.CurrentParticipantId);
            Assert.Equal(381, game.Remaining(Alice));
        }

        [Fact]
        public void Undo_AfterNextPlayerThrew_IsTurnLocked()
        {
            var game = X01();
            game.Throws("T20 T20 T20");
            game.Throws("S1");                         // Bob beginnt -> Alices Aufnahme gesperrt

            game.Undo();                               // Bobs Dart: erlaubt
            var result = game.Undo();                  // Alices Dart: gesperrt

            Assert.Equal(ThrowRejectReasonEnum.TurnLocked, result.RejectReason);
            Assert.Equal(321, game.Remaining(Alice));
            Assert.False(game.State.CanUndo);
        }

        [Fact]
        public void Undo_NothingThrown_IsRejected()
        {
            var game = X01();

            Assert.Equal(ThrowRejectReasonEnum.NothingToUndo, game.Undo().RejectReason);
        }

        [Fact]
        public void Undo_LegWinningDart_ReopensLeg()
        {
            var game = X01(startScore: 301, outMode: X01OutModeEnum.Straight);
            game.Throws("T20 T20 T20 Miss Miss Miss T20 T20 S1");
            Assert.Equal(2, game.State.CurrentLegNumber);

            game.Undo();

            Assert.Equal(1, game.State.CurrentLegNumber);
            Assert.Null(game.State.Legs[0].WinnerParticipantId);
            Assert.Equal(Alice, game.State.CurrentParticipantId);
            Assert.Equal(1, game.Remaining(Alice));
        }

        [Fact]
        public void Redo_RestoresUndoneDarts_InOrder()
        {
            var game = X01();
            game.Throws("T20 T19");
            game.Undo();
            game.Undo();

            game.Redo();
            game.Redo();

            Assert.Equal(441 - 57, game.Remaining(Alice));
            Assert.All(game.Log.Darts, d => Assert.False(d.IsRevoked));
            Assert.Equal(ThrowRejectReasonEnum.NothingToRedo, game.Redo().RejectReason);
        }

        [Fact]
        public void Redo_AfterNewDart_IsNotPossible()
        {
            var game = X01();
            game.Throws("T20");
            game.Undo();
            game.Throws("S5");

            Assert.False(game.State.CanRedo);
            Assert.Equal(ThrowRejectReasonEnum.NothingToRedo, game.Redo().RejectReason);
            Assert.Equal(496, game.Remaining(Alice));
        }

        [Fact]
        public void Redo_RestoresMostRecentlyUndone_NotOlderHistory()
        {
            var game = X01();
            game.Throws("T20 T20");
            game.Undo();                 // T20 (#2) zurück
            game.Throws("S1");           // neuer Dart #3
            game.Undo();                 // S1 zurück

            game.Redo();                 // nur S1 wiederherstellen

            Assert.Equal(501 - 60 - 1, game.Remaining(Alice));
            Assert.False(game.State.CanRedo);
        }

        [Fact]
        public void Undo_WithStaleVersion_IsConflict()
        {
            var game = X01();
            game.Throws("T20 T20");

            Assert.Equal(ThrowStatusEnum.Conflict, game.Undo(expectedVersion: 1).Status);
            Assert.Equal(2, game.Log.Darts.Count(d => !d.IsRevoked));
        }

        // ---------- Determinismus ----------

        [Fact]
        public void SubmitThenUndo_EqualsStateBefore_RandomizedGame()
        {
            var random = new Random(4711);
            var game = X01(startScore: 301, outMode: X01OutModeEnum.Double, legsToWin: 3);
            var allDarts = Enumerable.Range(0, 21)
                .SelectMany(s => s == 0 ? new[] { Dart.Miss } : new[] { Dart.S(s), Dart.D(s), Dart.T(s) })
                .Append(Dart.OuterBull).Append(Dart.Bullseye).ToArray();

            for (var i = 0; i < 400 && !game.State.IsFinished; i++)
            {
                var before = Snapshot(game);
                var dart = allDarts[random.Next(allDarts.Length)];

                Assert.True(game.Throw(dart).IsAccepted);

                if (random.Next(4) == 0 && game.State.CanUndo)
                {
                    var afterThrow = Snapshot(game);
                    Assert.True(game.Undo().IsAccepted);
                    Assert.Equal(before, Snapshot(game));

                    Assert.True(game.Redo().IsAccepted);
                    Assert.Equal(afterThrow, Snapshot(game));
                }

                // Neuaufbau aus dem Log liefert exakt denselben Stand.
                Assert.Equal(Snapshot(game), Snapshot(game.Engine.Replay(game.Setup, game.Log)));
            }
        }

        private static string Snapshot(GameDriver game) => Snapshot(game.State);

        private static string Snapshot(GameState state)
            => string.Join("|",
                state.CurrentLegNumber,
                state.CurrentParticipantId,
                state.DartsInCurrentTurn,
                state.WinnerParticipantId,
                string.Join(",", state.LegsWon.Values),
                string.Join(",", ((X01LegState)state.CurrentLeg).RemainingScores));
    }
}
