using Shared.Models.Internal.Game;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class SegmentTrainingModeTests
    {
        private static GameDriver Segment(Dart target, int darts, int players = 2)
            => new(new SegmentTrainingSettings { Target = target, DartCount = darts }, players);

        private static SegmentTrainingLegState Leg(GameDriver game) => (SegmentTrainingLegState)game.State.CurrentLeg;

        [Fact]
        public void OnlyExactTarget_CountsAsHit()
        {
            var game = Segment(Dart.D(16), 6);

            game.Throws("D16 S16 T16");

            Assert.Equal(1, Leg(game).GetHits(0));
            Assert.Equal(3, Leg(game).GetDartsRemaining(0));
            Assert.Equal(33.3m, Leg(game).GetHitRate(0));
        }

        [Fact]
        public void GameEnds_AfterAllDarts_MostHitsWins()
        {
            var game = Segment(Dart.D(16), 6);

            game.Throws("D16 Miss Miss");    // Alice 1
            game.Throws("D16 D16 Miss");     // Bob 2
            game.Throws("Miss Miss Miss");   // Alice fertig (1)
            Assert.False(game.State.IsFinished);
            game.Throws("D16 Miss Miss");    // Bob fertig (3)

            Assert.True(game.State.IsFinished);
            Assert.Equal(Bob, game.State.WinnerParticipantId);
        }

        [Fact]
        public void Bullseye_AsTarget()
        {
            var game = Segment(Dart.Bullseye, 3, players: 1);

            game.Throws("Bull 25 Bull");

            Assert.Equal(2, Leg(game).GetHits(0));
            Assert.True(game.State.IsFinished);
        }

        [Theory]
        [InlineData(16, 2, 10)]    // kein Vielfaches von 3
        [InlineData(16, 2, 303)]   // zu viele
        [InlineData(0, 1, 30)]     // daneben als Ziel
        [InlineData(25, 3, 30)]    // ungültiges Feld
        public void InvalidSettings_AreRejected(int segment, int multiplier, int darts)
            => Assert.NotEmpty(new SegmentTrainingSettings { Target = new Dart(segment, multiplier), DartCount = darts }.Validate());
    }
}
