using Shared.Enums;

namespace Shared.Models.Internal.Profile
{
    public class ProfileException : Exception
    {
        public ProfileErrorTypeEnum ErrorType { get; }

        public ProfileException(ProfileErrorTypeEnum errorType, string message, Exception? innerException = null)
            : base(message, innerException)
        {
            ErrorType = errorType;
        }
    }
}
