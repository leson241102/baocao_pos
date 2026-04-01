using System.Text.Json;
using System.Text.Json.Serialization;

namespace PancakeSync.Core.Models;

/// <summary>
/// Custom converter để xử lý DateTime nullable có thể là string hoặc null
/// </summary>
public class NullableDateTimeConverter : JsonConverter<DateTime?>
{
    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            var stringValue = reader.GetString();
            if (string.IsNullOrWhiteSpace(stringValue))
            {
                return null;
            }

            // Thử parse các format khác nhau
            if (DateTime.TryParse(stringValue, out var dateTime))
            {
                return dateTime;
            }

            // Nếu không parse được, return null thay vì throw exception
            return null;
        }

        if (reader.TokenType == JsonTokenType.Number)
        {
            // Có thể là Unix timestamp
            var timestamp = reader.GetInt64();
            return DateTimeOffset.FromUnixTimeSeconds(timestamp).DateTime;
        }

        // Nếu không phải string hoặc number, skip và return null
        return null;
    }

    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value.HasValue)
        {
            writer.WriteStringValue(value.Value);
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}

