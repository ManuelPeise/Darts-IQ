using Shared.Enums;

namespace Shared.Models.External.Bot
{
    /// <summary>Bot zur Auswahl beim Anlegen eines Spiels.</summary>
    public class BotDto
    {
        /// <summary>Schlüssel: System-Bot (z. B. "professional") oder eigener Bot ("own-{Id}").</summary>
        public string Key { get; set; } = null!;

        /// <summary>Id eigener Bots; null bei System-Bots.</summary>
        public long? Id { get; set; }

        /// <summary>Vorlage eigener Bots (System-Bot-Schlüssel).</summary>
        public string? BaseBotKey { get; set; }

        public int ProfileVersion { get; set; }

        /// <summary>Gespielte und gewonnene Spiele (eigene Bots, seit Erstellung).</summary>
        public int GamesPlayed { get; set; }
        public int GamesWon { get; set; }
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
