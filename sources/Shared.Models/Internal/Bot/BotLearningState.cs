namespace Shared.Models.Internal.Bot
{
    /// <summary>
    /// Lernstand eigener Bots. Kleine Lernschritte sammeln sich in <see cref="Progress"/> an
    /// (z. B. "skill.doubles": 0.7) und werden erst ab einem ganzen Punkt zu einer sichtbaren Änderung.
    /// </summary>
    public sealed record BotLearningState
    {
        public int GamesPlayed { get; init; }
        public int GamesWon { get; init; }

        /// <summary>Angesammelter Fortschritt je Merkmal (−1 … +1, ganze Punkte werden übernommen).</summary>
        public IReadOnlyDictionary<string, double> Progress { get; init; } = new Dictionary<string, double>();
    }
}
