using Logic.Game.Settings;
using Shared.Enums;
using Shared.Models.Internal.Game;

namespace Tests.Unit.Game
{
    public class GameSettingsSerializerTests
    {
        [Fact]
        public void X01_RoundTrip()
        {
            var settings = new X01Settings { StartScore = 701, OutMode = X01OutModeEnum.Straight, LegsToWin = 13 };

            var json = GameSettingsSerializer.Serialize(settings);
            var restored = GameSettingsSerializer.Deserialize(GameModeEnum.X01, json);

            Assert.Equal(settings, restored);
            Assert.Contains("\"outMode\":\"Straight\"", json);
        }
    }
}
