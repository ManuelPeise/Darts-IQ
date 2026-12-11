namespace Shared.Models.Internal.Bot
{
    /// <summary>
    /// Technische Fähigkeiten eines Bots (je 0–100). Getrennt von der Persönlichkeit:
    /// Skill beschreibt, wie genau er wirft, die Persönlichkeit, wie er mit Situationen umgeht.
    /// </summary>
    public sealed record BotSkill
    {
        /// <summary>Grundgenauigkeit – bestimmt maßgeblich den Average.</summary>
        public int Overall { get; init; } = 50;

        /// <summary>Treble-Bereich beim Punkten (T20/T19).</summary>
        public int Scoring { get; init; } = 50;

        /// <summary>Double-Ring.</summary>
        public int Doubles { get; init; } = 50;

        public int Bull { get; init; } = 50;

        /// <summary>Wegwahl und Ruhe auf dem Weg zum Double.</summary>
        public int Checkout { get; init; } = 50;

        /// <summary>Schwankung der Leistung zwischen Aufnahmen (hoch = konstant).</summary>
        public int ScoringConsistency { get; init; } = 50;

        /// <summary>Stärken/Schwächen einzelner Felder, z. B. "T20": +8, "D16": +5, "D3": -10.</summary>
        public IReadOnlyDictionary<string, int> FieldModifiers { get; init; } = new Dictionary<string, int>();
    }
}
