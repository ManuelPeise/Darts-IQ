using Shared.Enums;

namespace Shared.Models.Internal.Auth
{
    public class AuthException : Exception
    {
        public AuthErrorTypeEnum ErrorType { get; }

        public AuthException(AuthErrorTypeEnum errorType, string message) : base(message)
        {
            ErrorType = errorType;
        }
    }
}
