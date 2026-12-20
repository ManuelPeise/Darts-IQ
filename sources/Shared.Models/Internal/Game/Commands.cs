namespace Shared.Models.Internal.Game
{
    /// <param name="ThrowId">Vom Client erzeugt; Wiederholungen mit derselben Id werden erkannt.</param>
    /// <param name="ExpectedVersion">Version des Spielstands, den der Client gesehen hat.</param>
    public sealed record ThrowCommand(Guid ThrowId, long ParticipantId, long ExpectedVersion, int Segment, int Multiplier);

    /// <summary>
    /// Setzt eine ganze Aufnahme auf die angegebenen Darts (Kamera am Board): hängt neue an, ersetzt korrigierte.
    /// </summary>
    /// <param name="AfterSequence">Letzter gültiger Dart vor der Aufnahme.</param>
    /// <param name="Confirm">
    /// Darts gezogen: Ist der Zug vorbei, wird er gesperrt. Ohne Bestätigung wird ein Dart, der das Spiel beendet, zurückgehalten.
    /// </param>
    public sealed record SetTurnCommand(long ParticipantId, long AfterSequence, IReadOnlyList<TurnDart> Darts, bool Confirm);

    public sealed record TurnDart(Guid ThrowId, Dart Dart);

    public sealed record UndoCommand(long ExpectedVersion);

    public sealed record RedoCommand(long ExpectedVersion);
}
