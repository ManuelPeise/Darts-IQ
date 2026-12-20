using Shared.Models.Entities.Game;
using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Game
{
    /// <summary>Berechnet den Spielstand eines gespeicherten Spiels (Einstellungen + Darts über die Throw-Engine).</summary>
    public interface IGameStateProvider
    {
        GameState Replay(GameEntity game);

        /// <summary>Nur die Einstellungen, ohne die Darts auszuwerten.</summary>
        GameSettings GetSettings(GameEntity game);
    }
}
