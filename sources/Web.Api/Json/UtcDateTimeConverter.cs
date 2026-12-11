using System.Text.Json;
using System.Text.Json.Serialization;

namespace Web.Api.Json
{
    /// <summary>
    /// MySQL liefert DateTime ohne Zeitzone (Kind = Unspecified); gespeichert wird aber immer UTC.
    /// Ohne "Z" würden Browser die Zeit als lokale Zeit lesen (z. B. Ablauf einer Einladung 1 Stunde zu früh).
    /// </summary>
    public sealed class UtcDateTimeConverter : JsonConverter<DateTime>
    {
        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var value = reader.GetDateTime();
            return value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        {
            var utc = value.Kind switch
            {
                DateTimeKind.Local => value.ToUniversalTime(),
                DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
                _ => value
            };
            writer.WriteStringValue(utc);
        }
    }
}
