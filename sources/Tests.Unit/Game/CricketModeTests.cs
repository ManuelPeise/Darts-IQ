using Shared.Models.Internal.Game;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class CricketModeTests
    {
        private static GameDriver Cricket(int players = 2) => new(new CricketSettings { LegsToWin = 3 }, players);

        private static CricketLegState Leg(GameDriver game) => (CricketLegState)game.State.CurrentLeg;

        [Fact]
        public void Marks_CountByMultiplier_NonTargetsIgnored()
        {
            var game = Cricket();

            game.Throws("D20 S20 S5");

            Assert.Equal(3, Leg(game).GetMarks(0, 20));
            Assert.True(Leg(game).IsClosed(0, 20));
            Assert.Equal(0, Leg(game).GetPoints(0));
        }

        [Fact]
        public void ExtraMarks_ScorePoints_OnlyWhileAnOpponentIsOpen()
        {
            var game = Cricket();

            game.Throws("T20 T20 Miss");     // Alice: schließt 20, dann 60 Punkte (Bob offen)
            Assert.Equal(60, Leg(game).GetPoints(0));

            game.Throws("T20 Miss Miss");    // Bob schließt 20
            game.Throws("T20 Miss Miss");    // Alice: alle zu -> keine Punkte

            Assert.Equal(60, Leg(game).GetPoints(0));
            Assert.Equal(0, Leg(game).GetPoints(1));
        }

        [Fact]
        public void Bull_OuterIsOneMark_BullseyeIsTwo()
        {
            var game = Cricket();

            game.Throws("25 Bull Bull");     // 1 + 2 = 3 (zu), dann 2 Marks Überschuss = 50 Punkte

            Assert.True(Leg(game).IsClosed(0, 25));
            Assert.Equal(50, Leg(game).GetPoints(0));
        }

        [Fact]
        public void LegWon_WhenAllClosed_AndNotBehind()
        {
            var game = Cricket();

            game.Throws("T20 T19 T18");
            game.Throws("Miss Miss Miss");
            game.Throws("T17 T16 T15");
            game.Throws("Miss Miss Miss");
            game.Throws("Bull Bull");        // Bull zu + 25 Punkte -> gewonnen

            Assert.Equal(Alice, game.State.Legs[0].WinnerParticipantId);
            Assert.Equal(2, game.State.CurrentLegNumber);
        }

        [Fact]
        public void AllClosed_ButBehindOnPoints_IsNotWon()
        {
            var game = Cricket();

            game.Throws("T20 T18 T17");      // Alice
            game.Throws("T19 T19 Miss");     // Bob: 19 zu + 57 Punkte
            game.Throws("T19 T16 T15");      // Alice
            game.Throws("Miss Miss Miss");
            game.Throws("Bull Bull");        // Alice alles zu, aber 25 < 57

            Assert.Null(game.State.Legs[0].WinnerParticipantId);
            Assert.Equal(Alice, game.State.CurrentParticipantId);

            game.Throws("T20");              // + 60 -> 85 >= 57 -> gewonnen

            Assert.Equal(Alice, game.State.Legs[0].WinnerParticipantId);
        }

        [Fact]
        public void Solo_WinsByClosingEverything()
        {
            var game = Cricket(players: 1);

            game.Throws("T20 T19 T18 T17 T16 T15 Bull 25");

            Assert.Equal(Alice, game.State.Legs[0].WinnerParticipantId);
        }

        [Fact]
        public void InvalidLegsToWin_IsRejected()
            => Assert.NotEmpty(new CricketSettings { LegsToWin = 4 }.Validate());
    }
}
