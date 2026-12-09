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
            CricketSettings cricket => JsonSerializer.Serialize(new LegsJson(cricket.LegsToWin), Options),
            AroundTheClockSettings or Bobs27Settings => "{}",
            SegmentTrainingSettings segment => JsonSerializer.Serialize(
                new SegmentJson(segment.Target.Segment, segment.Target.Multiplier, segment.DartCount), Options),
            _ => throw new NotSupportedException($"Spielmodus {settings.Mode} wird nicht unterstützt.")
        };

        public static GameSettings Deserialize(GameModeEnum mode, string json) => mode switch
        {
            GameModeEnum.X01 => Read<X01Json>(json) is var x
                ? new X01Settings { StartScore = x.StartScore, OutMode = x.OutMode, LegsToWin = x.LegsToWin }
                : null!,
            GameModeEnum.Cricket => new CricketSettings { LegsToWin = Read<LegsJson>(json).LegsToWin },
            GameModeEnum.AroundTheClock => new AroundTheClockSettings(),
            GameModeEnum.Bobs27 => new Bobs27Settings(),
            GameModeEnum.SegmentTraining => Read<SegmentJson>(json) is var s
                ? new SegmentTrainingSettings { Target = new Dart(s.Segment, s.Multiplier), DartCount = s.DartCount }
                : null!,
            _ => throw new NotSupportedException($"Spielmodus {mode} wird nicht unterstützt.")
        };

        private static T Read<T>(string json)
            => JsonSerializer.Deserialize<T>(json, Options) ?? throw new InvalidOperationException($"Ungültige Einstellungen: {json}");

        private sealed record X01Json(int StartScore, X01OutModeEnum OutMode, int LegsToWin);

        private sealed record LegsJson(int LegsToWin);

        private sealed record SegmentJson(int Segment, int Multiplier, int DartCount);
    }
}
