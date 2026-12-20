namespace Shared.Models.Internal.Auth
{
    /// <summary>Claim-Namen im JWT (kurze JWT-Namen, kein Mapping auf .NET-URIs).</summary>
    public static class AuthClaimTypes
    {
        public const string UserId = "sub";
        public const string Name = "name";
        public const string Email = "email";
        public const string Role = "role";

        /// <summary>Eingabegerät (Board-Modus) statt Benutzer – kein "sub".</summary>
        public const string DeviceId = "device_id";

        /// <summary>Rolle eines Eingabegeräts.</summary>
        public const string DeviceRole = "Device";

        /// <summary>Kamera an einem Board – weder "sub" noch "device_id", damit sie nicht als Board handeln kann.</summary>
        public const string SensorId = "sensor_id";

        /// <summary>Rolle einer Kamera.</summary>
        public const string SensorRole = "Sensor";
    }
}
