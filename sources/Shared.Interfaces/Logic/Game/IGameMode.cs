using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Game
{
    /// <summary>
    /// Regeln eines Spielmodus. Kennt nur Punkte, Bust und Leg-Gewinn –
    /// Reihenfolge, Aufnahmen, Legs und Undo verwaltet die Throw-Engine.
    /// </summary>
    public interface IGameMode
    {
        GameSettings Settings { get; }

        LegState CreateLeg(IReadOnlyList<ParticipantInfo> participants);

        /// <summary>Wird vor der ersten Aufnahme eines Spielers aufgerufen (z. B. Stand für Bust merken).</summary>
        void BeginTurn(LegState leg, int participantIndex);

        DartOutcome ApplyDart(LegState leg, int participantIndex, Dart dart);

        IReadOnlyList<CheckoutRoute> GetSuggestions(LegState leg, int participantIndex, int dartsLeft);
    }
}
