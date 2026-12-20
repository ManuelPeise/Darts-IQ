namespace Shared.Models.Internal.Statistics
{
    /// <summary>Lage eines gezählten Darts auf der Scheibe in mm. <paramref name="ThrowId"/> verweist auf game_darts.</summary>
    public sealed record DartPosition(Guid ThrowId, double XMm, double YMm);
}
