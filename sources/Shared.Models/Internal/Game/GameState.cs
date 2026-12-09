namespace Shared.Models.Internal.Game
{
    /// <summary>Aus Einstellungen und gültigen Darts berechneter Spielstand (nie gespeichert).</summary>
    public sealed class GameState
    {
        public required GameSetup Setup { get; init; }
        public required long Version { get; init; }

        public required IReadOnlyList<LegRecord> Legs { get; init; }
        public required IReadOnlyDictionary<long, int> LegsWon { get; init; }

        public required int CurrentLegNumber { get; init; }

        /// <summary>Wer als Nächstes wirft; null wenn das Spiel beendet ist.</summary>
        public required long? CurrentParticipantId { get; init; }

        /// <summary>Bereits geworfene Darts der laufenden Aufnahme (0–2).</summary>
        public required int DartsInCurrentTurn { get; init; }

        public required long? WinnerParticipantId { get; init; }

        /// <summary>Spieler, die im aktuellen Leg bereits fertig sind (Trainingsmodi).</summary>
        public required IReadOnlyList<long> FinishedInCurrentLeg { get; init; }

        /// <summary>Modus-spezifischer Stand des aktuellen Legs (z. B. <see cref="X01LegState"/>).</summary>
        public required LegState CurrentLeg { get; init; }

        /// <summary>Checkout-Vorschläge für den Spieler am Zug (nur X01).</summary>
        public required IReadOnlyList<CheckoutRoute> Suggestions { get; init; }

        public required long LastActiveSequence { get; init; }
        public required long LockedThroughSequence { get; init; }
        public required bool CanUndo { get; init; }
        public required bool CanRedo { get; init; }

        public bool IsFinished => WinnerParticipantId != null;
    }

    public sealed record LegRecord(int LegNumber, long StarterParticipantId, long? WinnerParticipantId, IReadOnlyList<TurnRecord> Turns);

    /// <param name="IsComplete">3 Darts, Bust oder Leg-Ende.</param>
    public sealed record TurnRecord(long ParticipantId, int TurnNumber, IReadOnlyList<ThrownDart> Darts, bool IsBust, bool IsComplete)
    {
        /// <summary>Gewertete Punkte der Aufnahme (0 bei Bust).</summary>
        public int Points => IsBust ? 0 : Darts.Sum(d => d.Points);
    }

    public sealed record ThrownDart(long Sequence, Dart Dart, int Points);
}
