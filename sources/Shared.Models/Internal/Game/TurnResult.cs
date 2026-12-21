using Shared.Enums;

namespace Shared.Models.Internal.Game
{
    /// <summary>Ergebnis von <see cref="SetTurnCommand"/>.</summary>
    /// <param name="Result">Accepted, Duplicate (nichts zu ändern) oder Rejected.</param>
    /// <param name="Booked">Gezählte Darts in Reihenfolge; weitere Darts der Aufnahme sind überzählig.</param>
    /// <param name="IsWinPending">Der nächste Dart beendet das Spiel und wartet auf die Bestätigung.</param>
    /// <param name="MissingDarts">Darts bis zum Ende des Zuges; 0 = vorbei.</param>
    public sealed record TurnResult(ThrowResult Result, IReadOnlyList<RecordedDart> Booked, bool IsWinPending, int MissingDarts);

    /// <summary>Wer als Nächstes wirft und ab wo seine Darts gehören.</summary>
    public sealed record TurnStart(long ParticipantId, long AfterSequence, bool IsBotTurn, DetectionReviewEnum Review = DetectionReviewEnum.Off);
}
