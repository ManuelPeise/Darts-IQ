namespace Shared.Models.Internal.Game
{
    /// <summary>
    /// Ein erfasster Dart. Darts werden nie geändert oder gelöscht – Undo markiert sie als zurückgenommen.
    /// </summary>
    /// <param name="ThrowId">Vom Client erzeugte Id (Idempotenz).</param>
    /// <param name="Sequence">Fortlaufende Nummer im Spiel (1, 2, 3, …), auch über zurückgenommene Darts hinweg.</param>
    /// <param name="StartsTurn">Erster Dart einer Aufnahme. Sperrt alle vorherigen Darts gegen Undo – auch wenn er selbst zurückgenommen wird.</param>
    /// <param name="RevokedAtVersion">Version, mit der der Dart zurückgenommen wurde; null = gültig.</param>
    public sealed record RecordedDart(
        Guid ThrowId,
        long Sequence,
        long ParticipantId,
        Dart Dart,
        bool StartsTurn,
        long? RevokedAtVersion = null)
    {
        public bool IsRevoked => RevokedAtVersion != null;
    }

    /// <summary>Alle erfassten Darts eines Spiels und die Version für die Konflikterkennung.</summary>
    /// <param name="Version">Erhöht sich bei jeder Änderung (Wurf, Undo, Redo).</param>
    /// <param name="ConfirmedThroughSequence">Bis hier bestätigt (Darts gezogen, nur mit Kamera) und damit gesperrt.</param>
    public sealed record ThrowLog(IReadOnlyList<RecordedDart> Darts, long Version, long ConfirmedThroughSequence = 0)
    {
        public static ThrowLog Empty { get; } = new([], 0);

        public IEnumerable<RecordedDart> ActiveDarts => Darts.Where(d => !d.IsRevoked).OrderBy(d => d.Sequence);

        public long NextSequence => Darts.Count == 0 ? 1 : Darts.Max(d => d.Sequence) + 1;

        public long LastActiveSequence => Darts.Where(d => !d.IsRevoked).Select(d => d.Sequence).DefaultIfEmpty(0).Max();

        /// <summary>Alle Darts bis einschließlich dieser Sequence gehören zu abgeschlossenen Aufnahmen und sind gesperrt.</summary>
        public long LockedThroughSequence
            => Math.Max(ConfirmedThroughSequence, Darts.Where(d => d.StartsTurn).Select(d => d.Sequence - 1).DefaultIfEmpty(0).Max());
    }
}
