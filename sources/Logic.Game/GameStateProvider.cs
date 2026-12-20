using Logic.Game.Settings;
using Shared.Interfaces.Logic.Game;
using Shared.Models.Entities.Game;
using Shared.Models.Internal.Game;

namespace Logic.Game
{
    public class GameStateProvider : IGameStateProvider
    {
        private readonly IThrowEngine _engine;

        public GameStateProvider(IThrowEngine engine)
        {
            _engine = engine;
        }

        public GameState Replay(GameEntity game) => _engine.Replay(GameLogic.BuildSetup(game), GameLogic.BuildLog(game));

        public GameSettings GetSettings(GameEntity game) => GameSettingsSerializer.Deserialize(game.Mode, game.SettingsJson);
    }
}
