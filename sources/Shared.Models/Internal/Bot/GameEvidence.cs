using Shared.Models.Internal.Game;

namespace Shared.Models.Internal.Bot
{
    /// <summary>
    /// Was ein Bot in einem beendeten Spiel gezeigt hat. Gezielte Felder werden aus dem Rest abgeleitet
    /// (Rest ≤ 40 gerade bzw. 50 → Versuch auf das passende Double/Bull; Rest über 100 → Versuch auf T20).
    /// </summary>
    public sealed record GameEvidence
    {
        public bool IsX01 { get; init; }
        public bool Won { get; init; }
        public int LegsWon { get; init; }
        public bool CameBack { get; init; }
        public bool WonDecider { get; init; }
        public int TrebleAttempts { get; init; }
        public int TrebleHits { get; init; }
        public IReadOnlyDictionary<Dart, (int Attempts, int Hits)> Doubles { get; init; } = new Dictionary<Dart, (int, int)>();
        public double? ThreeDartAverage { get; init; }

        /// <summary>Versuche auf ein Double, die das Spiel entschieden hätten (Match-Darts).</summary>
        public int MatchDartAttempts { get; init; }
        public int MatchDartHits { get; init; }

        /// <summary>Punkte vollständiger Aufnahmen weit vor dem Finish (Rest über 170) – Grundlage für Scoring-Average und Konstanz.</summary>
        public IReadOnlyList<int> ScoringTurns { get; init; } = [];

        public int Darts { get; init; }

        /// <summary>Punkte aller gültigen Aufnahmen (Bust zählt 0) – für den Average über mehrere Spiele.</summary>
        public int Points { get; init; }

        /// <summary>Punkte vollständiger, gültiger Aufnahmen (für 180er, 140+ …).</summary>
        public IReadOnlyList<int> TurnPoints { get; init; } = [];

        /// <summary>Gecheckte Restpunkte je gewonnenem Leg.</summary>
        public IReadOnlyList<int> Checkouts { get; init; } = [];

        public int LegsPlayed { get; init; }

        public int DoubleAttempts => Doubles.Values.Sum(d => d.Attempts);
        public int DoubleHits => Doubles.Values.Sum(d => d.Hits);
    }
}
