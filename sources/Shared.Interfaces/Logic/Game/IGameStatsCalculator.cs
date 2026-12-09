using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Game
{
    public interface IGameStatsCalculator
    {
        /// <summary>Kennzahlen je Teilnehmer und abgeschlossenem Leg.</summary>
        IReadOnlyList<PlayerLegStats> Calculate(GameState state);
    }
}
