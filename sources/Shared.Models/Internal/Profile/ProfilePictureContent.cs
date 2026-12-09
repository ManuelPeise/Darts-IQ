namespace Shared.Models.Internal.Profile
{
    /// <summary>Profilbild zur Auslieferung über die API.</summary>
    public record ProfilePictureContent(byte[] Content, string ContentType, DateTime UpdatedAt);
}
