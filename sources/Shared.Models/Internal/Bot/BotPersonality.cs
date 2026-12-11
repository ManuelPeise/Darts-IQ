namespace Shared.Models.Internal.Bot
{
    /// <summary>Persönlichkeit eines Bots (je 0–100). Wirkt über das Pressure-System auf die Wurfsimulation.</summary>
    public sealed record BotPersonality
    {
        public int Consistency { get; init; } = 50;
        public int PressureResistance { get; init; } = 50;
        public int Confidence { get; init; } = 50;
        public int Aggression { get; init; } = 50;
        public int Focus { get; init; } = 50;
        public int Resilience { get; init; } = 50;
        public int ClutchFactor { get; init; } = 50;
        public int Adaptability { get; init; } = 50;
    }
}
