namespace Shared.Models.Internal.Game
{
    /// <param name="ThrowId">Vom Client erzeugt; Wiederholungen mit derselben Id werden erkannt.</param>
    /// <param name="ExpectedVersion">Version des Spielstands, den der Client gesehen hat.</param>
    public sealed record ThrowCommand(Guid ThrowId, long ParticipantId, long ExpectedVersion, int Segment, int Multiplier);

    public sealed record UndoCommand(long ExpectedVersion);

    public sealed record RedoCommand(long ExpectedVersion);
}
