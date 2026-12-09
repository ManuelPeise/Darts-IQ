namespace Shared.Models.Internal.Game
{
    /// <summary>Teilnehmer eines Spiels (Benutzer, Gast oder Bot) in Wurfreihenfolge.</summary>
    public sealed record ParticipantInfo(long Id, string Name);
}
