using Shared.Enums;

namespace Shared.Models.Internal.Game
{
    public class GameException : Exception
    {
        public GameErrorTypeEnum ErrorType { get; }

        public GameException(GameErrorTypeEnum errorType, string message) : base(message)
        {
            ErrorType = errorType;
        }
    }
}
