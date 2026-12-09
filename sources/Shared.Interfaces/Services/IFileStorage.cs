namespace Shared.Interfaces.Services
{
    /// <summary>
    /// Objektspeicher für Benutzerdateien (S3-kompatibel).
    /// Benutzerdateien werden niemals im Dateisystem des Servers abgelegt.
    /// </summary>
    public interface IFileStorage
    {
        /// <summary>Legt den Bucket an, falls er fehlt (nur wenn konfiguriert).</summary>
        Task EnsureContainerExistsAsync(CancellationToken ct = default);

        Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct = default);

        Task DeleteAsync(string key, CancellationToken ct = default);

        /// <summary>Zeitlich begrenzte URL zum Lesen des Objekts.</summary>
        Task<string> GetReadUrlAsync(string key, TimeSpan validFor, CancellationToken ct = default);
    }
}
