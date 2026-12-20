using Shared.Models.External.Bot;
using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Bots
{
    /// <summary>Bots für die Oberfläche: System-Bots, eigene Bots verwalten, Auswahl beim Anlegen eines Spiels.</summary>
    public interface IBotLogic
    {
        IReadOnlyList<BotDto> GetSystemBots();

        Task<IReadOnlyList<BotDto>> GetMineAsync(long userId, CancellationToken ct = default);

        /// <summary>
        /// Auswahl im Formular: eigene Bots und System-Bots.
        /// Am Eingabegerät gehören die eigenen Bots den dort verbundenen Spielern.
        /// </summary>
        Task<IReadOnlyList<BotDto>> GetAvailableAsync(GameActor actor, CancellationToken ct = default);

        Task<BotDto> CreateAsync(long userId, CreateBotRequest request, CancellationToken ct = default);

        Task<BotDto> UpdateAsync(long userId, long botId, UpdateBotRequest request, CancellationToken ct = default);

        Task DeleteAsync(long userId, long botId, CancellationToken ct = default);

        /// <summary>Spielstil des Spielers aus seinen X01-Spielen (Vorlage „Wie ich“).</summary>
        Task<StyleAnalysisDto> AnalyseStyleAsync(long userId, CancellationToken ct = default);

        /// <summary>Fähigkeiten eines eigenen Bots an den aktuellen Spielstil angleichen (Persönlichkeit bleibt).</summary>
        Task<BotDto> AdoptStyleAsync(long userId, long botId, CancellationToken ct = default);

        /// <summary>Statistik eines eigenen Bots (letzte 100 beendete X01-Spiele).</summary>
        Task<BotStatsDto> GetStatsAsync(long userId, long botId, CancellationToken ct = default);

        /// <summary>Entwicklungsgeschichte eines eigenen Bots (neueste zuerst).</summary>
        Task<IReadOnlyList<BotHistoryDto>> GetHistoryAsync(long userId, long botId, CancellationToken ct = default);
    }
}
