using Shared.Enums;

namespace Shared.Models.Internal.Online
{
    public class OnlineException : Exception
    {
        public OnlineErrorTypeEnum ErrorType { get; }

        public OnlineException(OnlineErrorTypeEnum errorType, string message) : base(message)
        {
            ErrorType = errorType;
        }
    }
}
