using Shared.Models.Internal.Game;

namespace Shared.Models.Internal.Bot
{
    /// <summary>Zusammengefasster Spielstil eines Spielers aus mehreren Spielen (Grundlage für „Wie ich“).</summary>
    public sealed record PlayerStyle(
        int Games,
        int Darts,
        double? ScoringAverage,
        int TrebleAttempts,
        int TrebleHits,
        IReadOnlyDictionary<Dart, (int Attempts, int Hits)> Doubles,
        int MatchDartAttempts,
        int MatchDartHits,
        double? TurnVariation)
    {
        public int DoubleAttempts => Doubles.Values.Sum(d => d.Attempts);
        public int DoubleHits => Doubles.Values.Sum(d => d.Hits);
        public bool Enough => Games >= BotRules.StyleMinGames && Darts >= BotRules.StyleMinDarts;
    }
}
