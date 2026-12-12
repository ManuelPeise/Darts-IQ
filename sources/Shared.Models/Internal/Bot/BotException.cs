using Shared.Enums;

namespace Shared.Models.Internal.Bot
{
    public class BotException : Exception
    {
        public BotErrorTypeEnum ErrorType { get; }

        public BotException(BotErrorTypeEnum errorType, string message) : base(message)
        {
            ErrorType = errorType;
        }
    }
}
