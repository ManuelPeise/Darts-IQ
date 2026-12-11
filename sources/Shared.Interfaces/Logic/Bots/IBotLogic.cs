using Shared.Models.External.Bot;

namespace Shared.Interfaces.Logic.Bots
{
    /// <summary>Bots für die Oberfläche (Auswahl, später eigene Bots und Statistik).</summary>
    public interface IBotLogic
    {
        IReadOnlyList<BotDto> GetSystemBots();
    }
}
