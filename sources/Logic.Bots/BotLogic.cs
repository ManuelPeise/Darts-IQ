using Shared.Interfaces.Logic.Bots;
using Shared.Models.External.Bot;
using Shared.Models.Internal.Bot;

namespace Logic.Bots
{
    public sealed class BotLogic : IBotLogic
    {
        private readonly IBotCatalog _catalog;

        public BotLogic(IBotCatalog catalog)
        {
            _catalog = catalog;
        }

        public IReadOnlyList<BotDto> GetSystemBots()
            => _catalog.SystemBots.OrderBy(b => b.StrengthLevel).ThenBy(b => b.Skill.Overall).Select(ToDto).ToList();

        internal static BotDto ToDto(BotProfile p) => new()
        {
            Key = p.Key,
            Name = p.Name,
            Archetype = p.Archetype,
            Description = p.Description,
            StrengthLevel = p.StrengthLevel,
            Skill = new BotSkillDto
            {
                Overall = p.Skill.Overall, Scoring = p.Skill.Scoring, Doubles = p.Skill.Doubles, Bull = p.Skill.Bull,
                Checkout = p.Skill.Checkout, ScoringConsistency = p.Skill.ScoringConsistency
            },
            Personality = new BotPersonalityDto
            {
                Consistency = p.Personality.Consistency, PressureResistance = p.Personality.PressureResistance,
                Confidence = p.Personality.Confidence, Aggression = p.Personality.Aggression, Focus = p.Personality.Focus,
                Resilience = p.Personality.Resilience, ClutchFactor = p.Personality.ClutchFactor, Adaptability = p.Personality.Adaptability
            }
        };
    }
}
