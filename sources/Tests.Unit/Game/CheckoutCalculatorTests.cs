using Logic.Game.Modes;
using Shared.Enums;
using static Tests.Unit.Game.GameDriver;

namespace Tests.Unit.Game
{
    public class CheckoutCalculatorTests
    {
        private static string Best(int remaining, int dartsLeft = 3, X01OutModeEnum outMode = X01OutModeEnum.Double)
            => CheckoutCalculator.GetRoutes(remaining, dartsLeft, outMode).FirstOrDefault()?.ToString() ?? "";

        [Theory]
        [InlineData(170, "T20 T20 Bull")]
        [InlineData(100, "T20 D20")]
        [InlineData(50, "Bull")]
        [InlineData(40, "D20")]
        [InlineData(32, "D16")]
        [InlineData(2, "D1")]
        [InlineData(3, "S1 D1")]
        public void DoubleOut_BestRoute(int remaining, string expected)
            => Assert.Equal(expected, Best(remaining));

        [Theory]
        [InlineData(169)]
        [InlineData(168)]
        [InlineData(166)]
        [InlineData(165)]
        [InlineData(163)]
        [InlineData(162)]
        [InlineData(159)]
        [InlineData(171)]
        [InlineData(1)]
        public void DoubleOut_NoCheckout(int remaining)
            => Assert.Empty(CheckoutCalculator.GetRoutes(remaining, 3, X01OutModeEnum.Double));

        [Fact]
        public void DoubleOut_RespectsDartsLeft()
        {
            Assert.Empty(CheckoutCalculator.GetRoutes(100, 1, X01OutModeEnum.Double));
            Assert.Equal("T20 D20", Best(100, dartsLeft: 2));
            Assert.Empty(CheckoutCalculator.GetRoutes(170, 2, X01OutModeEnum.Double));
        }

        [Fact]
        public void AllRoutes_AreValidCheckouts()
        {
            for (var remaining = 2; remaining <= 170; remaining++)
            {
                foreach (var route in CheckoutCalculator.GetRoutes(remaining, 3, X01OutModeEnum.Double, maxRoutes: 10))
                {
                    Assert.Equal(remaining, route.Darts.Sum(d => d.Score));
                    Assert.True(route.Darts[^1].IsDouble, $"{remaining}: {route}");
                    Assert.InRange(route.Darts.Count, 1, 3);
                }
            }
        }

        [Theory]
        [InlineData(60, 1, "T20")]
        [InlineData(1, 1, "S1")]
        [InlineData(180, 3, "T20 T20 T20")]
        public void StraightOut_Routes(int remaining, int dartsLeft, string expected)
            => Assert.Equal(expected, Best(remaining, dartsLeft, X01OutModeEnum.Straight));

        [Fact]
        public void GameState_ProvidesSuggestions_ForPlayerOnTurn()
        {
            var game = X01(startScore: 301);
            game.Throws("T20 T20 T20 Miss Miss Miss");   // Alice 121, wieder am Zug

            Assert.NotEmpty(game.State.Suggestions);
            Assert.Equal(121, game.State.Suggestions[0].Darts.Sum(d => d.Score));

            game.Throws("T20");                           // 61, noch 2 Darts
            Assert.All(game.State.Suggestions, r => Assert.True(r.Darts.Count <= 2));
        }
    }
}
