namespace Shared.Enums
{
    /// <summary>Aufnahme an einem Board mit Kamera.</summary>
    public enum BoardVisitStatusEnum
    {
        /// <summary>Darts stecken; jeder Dart ist korrigierbar.</summary>
        Open = 0,

        /// <summary>Darts gezogen, aber weniger als drei erkannt: Das Board fragt nach den fehlenden.</summary>
        AwaitingDarts = 1,

        /// <summary>Bestätigt (gezogen) oder verworfen.</summary>
        Closed = 2,

        /// <summary>Darts gezogen, aber noch nicht geprüft (<see cref="DetectionReviewEnum"/>): Das Board legt sie vor, korrigieren bleibt erlaubt.</summary>
        AwaitingReview = 3
    }
}
