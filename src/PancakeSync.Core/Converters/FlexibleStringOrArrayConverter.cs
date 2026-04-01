using System.Text.Json;
using System.Text.Json.Serialization;

namespace PancakeSync.Core.Converters;

/// <summary>
/// Converter để chấp nhận cả string và array cho string properties
/// Nếu là array, sẽ serialize thành JSON string
/// </summary>
public class FlexibleStringOrArrayConverter : JsonConverter<string?>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString();
        }
        else if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.GetInt64().ToString();
        }
        else if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }
        else if (reader.TokenType == JsonTokenType.StartArray)
        {
            // Đọc toàn bộ array và serialize thành JSON string
            using var document = JsonDocument.ParseValue(ref reader);
            return document.RootElement.GetRawText();
        }
        else
        {
            // Bỏ qua các token type khác (object, etc.) và trả về null
            reader.Skip();
            return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value == null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value);
        }
    }
}

