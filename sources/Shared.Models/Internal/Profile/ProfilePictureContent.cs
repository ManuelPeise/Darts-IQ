namespace Shared.Models.Internal.Profile
{
    /// <summary>Profilbild zur Auslieferung über die API.</summary>
    /// <param name="IsPublic">true, wenn das Bild ohne Anmeldung sichtbar ist (steuert Cache-Control).</param>
    public record ProfilePictureContent(byte[] Content, string ContentType, DateTime UpdatedAt, bool IsPublic);
}
