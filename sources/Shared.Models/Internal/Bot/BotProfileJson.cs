using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shared.Models.Internal.Bot
{
    /// <summary>Speicherformat des Profil-Schnappschusses am Teilnehmer (JSON, fehlende Felder → Standardwerte).</summary>
    public static class BotProfileJson
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() }
        };

        public static string Serialize(BotProfile profile) => JsonSerializer.Serialize(profile, Options);

        public static BotProfile? Deserialize(string? json)
            => string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<BotProfile>(json, Options);
    }
}
