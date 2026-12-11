using Shared.Interfaces.Logic.Bots;
using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Bots
{
    /// <summary>
    /// Phase 1: Zielwahl und Wurf noch über den bewährten <see cref="IBotPlayer"/> mit der Stärke des Profils –
    /// das Spielverhalten ändert sich dadurch nicht. Phase 2 ersetzt den Wurf durch die Simulation auf der Scheibe
    /// (Skill, Persönlichkeit, Druck) und die Zielwahl durch die Decision-Engine.
    /// </summary>
    public sealed class BotBrain : IBotBrain
    {
        private readonly IBotPlayer _legacy;

        public BotBrain(IBotPlayer legacy)
        {
            _legacy = legacy;
        }

        public Dart NextDart(BotContext context)
        {
            var target = _legacy.ChooseTarget(context.State, context.ParticipantIndex);
            return _legacy.Throw(target, context.Profile.StrengthLevel);
        }
    }
}
