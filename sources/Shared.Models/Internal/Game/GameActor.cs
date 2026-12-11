namespace Shared.Models.Internal.Game
{
    /// <summary>
    /// Wer handelt: ein angemeldeter Benutzer (eigene Darts) oder ein Eingabegerät (für verbundene Spieler,
    /// eigene Gäste und Bots seiner Spiele).
    /// </summary>
    public sealed record GameActor(long? UserId, long? DeviceId)
    {
        public static GameActor User(long userId) => new(userId, null);
        public static GameActor Device(long deviceId) => new(null, deviceId);

        public bool IsDevice => DeviceId != null;
    }
}
