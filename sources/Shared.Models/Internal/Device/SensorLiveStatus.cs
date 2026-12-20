using Shared.Enums;

namespace Shared.Models.Internal.Device
{
    /// <summary>Letzte Statusmeldung einer Kamera.</summary>
    /// <param name="Problem">Ursache einer Störung als Text für den Spieler, sonst null.</param>
    public sealed record SensorLiveStatus(SensorStateEnum State, string? Problem, DateTime SeenAt)
    {
        public bool IsOnlineAt(DateTime now) => now - SeenAt < SensorRules.OfflineAfter;
    }
}
