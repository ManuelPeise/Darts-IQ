namespace Shared.Models.Internal
{
    /// <summary>
    /// Wird von der Unit of Work geworfen, wenn beim Speichern ein paralleler Zugriff erkannt wurde
    /// (Concurrency-Token oder eindeutiger Index verletzt).
    /// </summary>
    public class ConcurrencyConflictException : Exception
    {
        public ConcurrencyConflictException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
