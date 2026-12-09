namespace Shared.Models.Internal.Game
{
    /// <summary>Ergebnis eines Darts aus Sicht des Spielmodus.</summary>
    /// <param name="Points">Gewertete Punkte des Darts (0 bei Bust).</param>
    /// <param name="IsBust">Aufnahme wird verworfen und endet sofort.</param>
    /// <param name="IsLegWon">Spieler hat das Leg gewonnen.</param>
    public readonly record struct DartOutcome(int Points, bool IsBust, bool IsLegWon);
}
