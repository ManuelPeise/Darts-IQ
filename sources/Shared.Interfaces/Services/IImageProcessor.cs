using Shared.Models.Internal.Files;

namespace Shared.Interfaces.Services
{
    public interface IImageProcessor
    {
        /// <summary>
        /// Prüft das Bild (Format am Inhalt, Pixelanzahl), schneidet es quadratisch zu,
        /// entfernt alle Metadaten (EXIF/GPS) und kodiert es neu.
        /// Wirft <c>ProfileException(InvalidImage)</c> bei ungültigen Daten.
        /// </summary>
        Task<ProcessedImage> ProcessProfilePictureAsync(Stream input, CancellationToken ct = default);
    }
}
