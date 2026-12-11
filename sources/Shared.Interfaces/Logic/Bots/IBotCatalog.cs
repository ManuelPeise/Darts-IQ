using Shared.Models.Internal.Bot;

namespace Shared.Interfaces.Logic.Bots
{
    /// <summary>Von der Anwendung bereitgestellte Bots (System-Bots).</summary>
    public interface IBotCatalog
    {
        IReadOnlyList<BotProfile> SystemBots { get; }

        /// <summary>System-Bot zum Schlüssel oder null.</summary>
        BotProfile? Find(string key);
    }
}
