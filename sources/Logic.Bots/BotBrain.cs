using Logic.Bots.Engines;
using Logic.Bots.Simulation;
using Shared.Interfaces.Logic.Bots;
using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Bots
{
    /// <summary>
    /// Gehirn eines Bots mit Profil:
    /// 1. Ziel wählen (X01: <see cref="DecisionEngine"/>, sonst die Regeln des <see cref="IBotPlayer"/>),
    /// 2. Streuung bestimmen: Feld-Skill × Form der Aufnahme × Druck,
    /// 3. Wurf auf der Scheibe simulieren (<see cref="ThrowSimulator"/>), reproduzierbar über den Seed.
    /// </summary>
    public sealed class BotBrain : IBotBrain
    {
        private readonly IBotPlayer _rules;

        public BotBrain(IBotPlayer rules)
        {
            _rules = rules;
        }

        public Dart NextDart(BotContext context)
        {
            var situation = new BotSituation(context);
            var target = DecisionEngine.ChooseTarget(situation) ?? _rules.ChooseTarget(context.State, context.ParticipantIndex);
            var sigma = Sigma(situation, target);
            return ThrowSimulator.Throw(target, sigma, new Random(context.Seed));
        }

        /// <summary>Streuung für diesen Dart (öffentlich für Tests und das Balancing).</summary>
        public static double Sigma(BotSituation situation, Dart target)
        {
            var profile = situation.Context.Profile;
            return SkillModel.FieldSigma(profile.Skill, target)
                   * FormEngine.Factor(situation)
                   * PressureEngine.Factor(profile.Personality, PressureEngine.Pressure(situation, target));
        }
    }
}
