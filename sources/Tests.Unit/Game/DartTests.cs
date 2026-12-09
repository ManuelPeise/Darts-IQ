using Shared.Models.Internal.Game;

namespace Tests.Unit.Game
{
    public class DartTests
    {
        [Theory]
        [InlineData(0, 1, true, 0)]
        [InlineData(20, 3, true, 60)]
        [InlineData(1, 2, true, 2)]
        [InlineData(25, 1, true, 25)]
        [InlineData(25, 2, true, 50)]
        [InlineData(25, 3, false, 0)]
        [InlineData(0, 2, false, 0)]
        [InlineData(21, 1, false, 0)]
        [InlineData(-1, 1, false, 0)]
        [InlineData(20, 0, false, 0)]
        [InlineData(20, 4, false, 0)]
        public void Validity_AndScore(int segment, int multiplier, bool valid, int score)
        {
            var dart = new Dart(segment, multiplier);

            Assert.Equal(valid, dart.IsValid);
            Assert.Equal(score, dart.Score);
        }

        [Fact]
        public void Bullseye_CountsAsDouble_OuterBullDoesNot()
        {
            Assert.True(Dart.Bullseye.IsDouble);
            Assert.False(Dart.OuterBull.IsDouble);
            Assert.False(Dart.Miss.IsDouble);
        }

        [Theory]
        [InlineData("T20", 20, 3)]
        [InlineData("d16", 16, 2)]
        [InlineData("S5", 5, 1)]
        [InlineData("25", 25, 1)]
        [InlineData("Bull", 25, 2)]
        [InlineData("Miss", 0, 1)]
        public void Parse_AndToString_RoundTrip(string text, int segment, int multiplier)
        {
            var dart = Dart.Parse(text);

            Assert.Equal(new Dart(segment, multiplier), dart);
            Assert.Equal(dart, Dart.Parse(dart.ToString()));
        }

        [Theory]
        [InlineData("T25")]
        [InlineData("X20")]
        [InlineData("D21")]
        [InlineData("")]
        public void Parse_Invalid_Throws(string text)
            => Assert.Throws<FormatException>(() => Dart.Parse(text));
    }
}
