namespace Shared.Models.Internal.Files
{
    /// <summary>Geprüftes, neu kodiertes Bild ohne Metadaten.</summary>
    public record ProcessedImage(byte[] Content, string ContentType, string FileExtension);
}
