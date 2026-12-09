using System.Text.Json;
using System.Text.Json.Serialization;
using Shared.Enums;
using Shared.Models.Internal.Game;

namespace Logic.Game.Settings
{
    /// <summary>Speichert modus-spezifische Einstellungen als JSON in der Spiel-Tabelle.</summary>
    public static class GameSettingsSerializer
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() }
        };

        public static string Serialize(GameSettings settings) => settings switch
        {
            X01Settings x01 => JsonSerializer.Serialize(new X01Json(x01.StartScore, x01.OutMode, x01.LegsToWin), Options),
            _ => throw new NotSupportedException($"Spielmodus {settings.Mode} wird nicht unterstützt.")
        };

        public static GameSettings Deserialize(GameModeEnum mode, string json) => mode switch
        {
            GameModeEnum.X01 => JsonSerializer.Deserialize<X01Json>(json, Options) is { } x
                ? new X01Settings { StartScore = x.StartScore, OutMode = x.OutMode, LegsToWin = x.LegsToWin }
                : throw new InvalidOperationException("Ungültige X01-Einstellungen."),
            _ => throw new NotSupportedException($"Spielmodus {mode} wird nicht unterstützt.")
        };

        private sealed record X01Json(int StartScore, X01OutModeEnum OutMode, int LegsToWin);
    }
}
