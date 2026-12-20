namespace Shared.Models.Internal.Device
{
    /// <summary>Wohin eine Kamera gerade gehört.</summary>
    public sealed record SensorTarget(long DeviceId, long? ActiveGameId);
}
