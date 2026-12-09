using Shared.Enums;

namespace Shared.Models.Internal.Admin
{
    public class AdminException : Exception
    {
        public AdminErrorTypeEnum ErrorType { get; }

        public AdminException(AdminErrorTypeEnum errorType, string message) : base(message)
        {
            ErrorType = errorType;
        }
    }
}
