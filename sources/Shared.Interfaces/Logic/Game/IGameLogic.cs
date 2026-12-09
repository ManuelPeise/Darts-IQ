using Shared.Models.External;
using Shared.Models.External.Game;
using Shared.Enums;
using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Game
{
    /// <summary>
    /// Spiele für die API: anlegen, Würfe erfassen (über die Throw-Engine), Undo/Redo, Bot-Würfe, Spielstand.
    /// <paramref name="userId"/> ist der angemeldete Benutzer.
    /// </summary>
    public interface IGameLogic
    {
        Task<GameStateDto> CreateGameAsync(long userId, CreateGameRequest request, CancellationToken ct = default);

        /// <summary>Für Ersteller und teilnehmende Benutzer.</summary>
        Task<GameStateDto> GetStateAsync(long userId, long gameId, CancellationToken ct = default);

        Task<PagedResult<GameSummaryDto>> GetGamesAsync(long userId, GameListQuery query, CancellationToken ct = default);

        /// <summary>Nur der Ersteller (bedient das Gerät bei lokalen Spielen).</summary>
        Task<ThrowResponseDto> ThrowAsync(long userId, long gameId, ThrowRequest request, CancellationToken ct = default);

        Task<ThrowResponseDto> UndoAsync(long userId, long gameId, VersionRequest request, CancellationToken ct = default);

        Task<ThrowResponseDto> RedoAsync(long userId, long gameId, VersionRequest request, CancellationToken ct = default);

        /// <summary>Lässt den Bot am Zug genau einen Dart werfen.</summary>
        Task<ThrowResponseDto> BotThrowAsync(long userId, long gameId, VersionRequest request, CancellationToken ct = default);

        /// <summary>Online: Spiel aufgeben – der Gegner gewinnt.</summary>
        Task<GameStateDto> ForfeitAsync(long userId, long gameId, CancellationToken ct = default);

        /// <summary>Ids der laufenden Online-Spiele des Benutzers (für Anwesenheits-Meldungen).</summary>
        Task<IReadOnlyList<long>> GetActiveOnlineGameIdsAsync(long userId, CancellationToken ct = default);

        /// <summary>Online: Sieg beanspruchen, wenn der Gegner am Zug ist und lange genug getrennt war.</summary>
        Task<GameStateDto> ClaimTimeoutWinAsync(long userId, long gameId, CancellationToken ct = default);

        /// <summary>Prüft Modus und Einstellungen eines Online-Spiels (wirft GameException bei Fehlern).</summary>
        void ValidateOnlineSettings(GameModeEnum mode, X01SettingsDto? x01, CricketSettingsDto? cricket);

        /// <summary>Legt das Online-Spiel an (nur über Logic.Online, ohne SaveChanges-Aufruf von außen nötig).</summary>
        Task<GameStateDto> CreateOnlineGameAsync(OnlineGameSetup setup, CancellationToken ct = default);
    }
}
