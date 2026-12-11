using Shared.Enums;

namespace Shared.Models.External.Bot
{
    /// <summary>Bot zur Auswahl beim Anlegen eines Spiels.</summary>
    public class BotDto
    {
        public string Key { get; set; } = null!;
        public string Name { get; set; } = null!;
        public BotArchetypeEnum Archetype { get; set; }
        public string Description { get; set; } = "";

        /// <summary>Vergleichbare Stärke 1–5.</summary>
        public int StrengthLevel { get; set; }

        public BotSkillDto Skill { get; set; } = new();
        public BotPersonalityDto Personality { get; set; } = new();
    }

    public class BotSkillDto
    {
        public int Overall { get; set; }
        public int Scoring { get; set; }
        public int Doubles { get; set; }
        public int Bull { get; set; }
        public int Checkout { get; set; }
        public int ScoringConsistency { get; set; }
    }

    public class BotPersonalityDto
    {
        public int Consistency { get; set; }
        public int PressureResistance { get; set; }
        public int Confidence { get; set; }
        public int Aggression { get; set; }
        public int Focus { get; set; }
        public int Resilience { get; set; }
        public int ClutchFactor { get; set; }
        public int Adaptability { get; set; }
    }
}
