using Shared.Models.External;
using Shared.Models.External.Game;
using Shared.Enums;
using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Game
{
    /// <summary>
    /// Spiele für die API: anlegen, Würfe erfassen (über die Throw-Engine), Undo/Redo, Bot-Würfe, Spielstand.
    /// Handelnd ist ein <see cref="GameActor"/>: angemeldeter Benutzer oder Eingabegerät (Board-Modus).
    /// Jeder gibt nur die Darts ein, die er eingeben darf (eigene; Gäste/Bots der Ersteller; Gerät für verbundene Spieler).
    /// </summary>
    public interface IGameLogic
    {
        Task<GameStateDto> CreateGameAsync(GameActor actor, CreateGameRequest request, CancellationToken ct = default);

        /// <summary>Benutzer: Ersteller und Teilnehmer. Gerät: seine eigenen Spiele.</summary>
        Task<GameStateDto> GetStateAsync(GameActor actor, long gameId, CancellationToken ct = default);

        Task<PagedResult<GameSummaryDto>> GetGamesAsync(long userId, GameListQuery query, CancellationToken ct = default);

        Task<ThrowResponseDto> ThrowAsync(GameActor actor, long gameId, ThrowRequest request, CancellationToken ct = default);

        Task<ThrowResponseDto> UndoAsync(GameActor actor, long gameId, VersionRequest request, CancellationToken ct = default);

        Task<ThrowResponseDto> RedoAsync(GameActor actor, long gameId, VersionRequest request, CancellationToken ct = default);

        /// <summary>Lässt den Bot am Zug genau einen Dart werfen (nur der Ersteller).</summary>
        Task<ThrowResponseDto> BotThrowAsync(GameActor actor, long gameId, VersionRequest request, CancellationToken ct = default);

        // ---- Kamera am Board (über Logic.Devices)

        /// <summary>Wer als Nächstes wirft; null, wenn das Spiel beendet ist.</summary>
        Task<TurnStart?> GetTurnStartAsync(GameActor actor, long gameId, CancellationToken ct = default);

        /// <summary>
        /// Setzt die Aufnahme auf die angegebenen Darts und speichert (mit allen offenen Änderungen der Unit of Work).
        /// Wirft <c>ConcurrencyConflictException</c> bei parallelem Zugriff, <c>GameException</c>, wenn die Aufnahme nicht (mehr) passt.
        /// </summary>
        Task<TurnResult> SetTurnAsync(GameActor actor, long gameId, SetTurnCommand command, CancellationToken ct = default);

        // Bequeme Varianten für angemeldete Benutzer.
        Task<GameStateDto> CreateGameAsync(long userId, CreateGameRequest request, CancellationToken ct = default)
            => CreateGameAsync(GameActor.User(userId), request, ct);

        Task<GameStateDto> GetStateAsync(long userId, long gameId, CancellationToken ct = default)
            => GetStateAsync(GameActor.User(userId), gameId, ct);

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
