using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Game;

namespace Logic.Game.Modes
{
    public static class GameModeFactory
    {
        public static IGameMode Create(GameSettings settings) => settings switch
        {
            X01Settings x01 => new X01Mode(x01),
            CricketSettings cricket => new CricketMode(cricket),
            AroundTheClockSettings clock => new AroundTheClockMode(clock),
            Bobs27Settings bobs => new Bobs27Mode(bobs),
            SegmentTrainingSettings segment => new SegmentTrainingMode(segment),
            _ => throw new NotSupportedException($"Spielmodus {settings.Mode} ist noch nicht implementiert.")
        };
    }
}
