using Shared.Enums;

namespace Shared.Models.Internal.Game
{
    /// <summary>Ergebnis eines Wurfs, Undo oder Redo – inklusive neuem Log und neuem Spielstand.</summary>
    /// <param name="Dart">Betroffener Dart (neu, zurückgenommen, wiederhergestellt oder – bei Duplicate – der bekannte).</param>
    public sealed record ThrowResult(
        ThrowStatusEnum Status,
        ThrowRejectReasonEnum? RejectReason,
        ThrowLog Log,
        GameState State,
        RecordedDart? Dart = null)
    {
        public bool IsAccepted => Status == ThrowStatusEnum.Accepted;

        public static ThrowResult Accepted(ThrowLog log, GameState state, RecordedDart dart)
            => new(ThrowStatusEnum.Accepted, null, log, state, dart);

        public static ThrowResult Duplicate(ThrowLog log, GameState state, RecordedDart dart)
            => new(ThrowStatusEnum.Duplicate, null, log, state, dart);

        public static ThrowResult Rejected(ThrowRejectReasonEnum reason, ThrowLog log, GameState state)
            => new(ThrowStatusEnum.Rejected, reason, log, state);

        public static ThrowResult Conflict(ThrowLog log, GameState state)
            => new(ThrowStatusEnum.Conflict, null, log, state);
    }
}
