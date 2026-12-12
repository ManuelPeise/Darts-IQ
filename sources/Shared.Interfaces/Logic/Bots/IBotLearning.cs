using Shared.Models.Entities.Game;
using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Bots
{
    /// <summary>Eigene Bots lernen aus beendeten Spielen (einmal je Bot und Spiel, gespeichert mit dem Spielstand).</summary>
    public interface IBotLearning
    {
        Task LearnFromGameAsync(GameEntity game, GameState state, CancellationToken ct = default);
    }
}
