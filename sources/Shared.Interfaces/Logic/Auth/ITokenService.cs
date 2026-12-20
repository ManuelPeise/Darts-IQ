using Shared.Models.Entities.User;
using Shared.Models.Internal.Auth;

namespace Shared.Interfaces.Logic.Auth
{
    public interface ITokenService
    {
        AccessTokenResult CreateAccessToken(UserEntity user);

        /// <summary>Zugangstoken für ein Eingabegerät (Claims device_id, name, role=Device).</summary>
        AccessTokenResult CreateDeviceAccessToken(long deviceId, string deviceName);

        /// <summary>Zugangstoken für eine Kamera am Board (Claims sensor_id, name, role=Sensor).</summary>
        AccessTokenResult CreateSensorAccessToken(long sensorId, string sensorName);
        RefreshTokenResult CreateRefreshToken();
        string HashToken(string token);
    }
}
