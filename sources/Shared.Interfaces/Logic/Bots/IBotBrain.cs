using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Bots
{
    /// <summary>Entscheidet und wirft für einen Bot mit Profil: liefert den nächsten Dart.</summary>
    public interface IBotBrain
    {
        Dart NextDart(BotContext context);
    }
}
