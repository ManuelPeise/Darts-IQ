using Shared.Enums;

namespace Shared.Models.Internal.Device
{
    public class DeviceException : Exception
    {
        public DeviceErrorTypeEnum ErrorType { get; }

        public DeviceException(DeviceErrorTypeEnum errorType, string message) : base(message)
        {
            ErrorType = errorType;
        }
    }
}
