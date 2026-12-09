namespace Shared.Models.Internal.Game
{
    /// <summary>Ergebnis eines Darts aus Sicht des Spielmodus.</summary>
    /// <param name="Points">Gewertete Punkte des Darts (0 bei Bust; bei Bob's 27 auch negativ).</param>
    /// <param name="IsBust">Aufnahme wird verworfen und endet sofort.</param>
    /// <param name="IsLegWon">Spieler hat das Leg gewonnen.</param>
    /// <param name="IsParticipantFinished">
    /// Spieler ist in diesem Leg fertig, ohne es direkt zu gewinnen (Trainingsmodi). Er wird danach übersprungen;
    /// sind alle fertig, bestimmt der Modus den Gewinner.
    /// </param>
    public readonly record struct DartOutcome(int Points, bool IsBust, bool IsLegWon, bool IsParticipantFinished = false);
}
