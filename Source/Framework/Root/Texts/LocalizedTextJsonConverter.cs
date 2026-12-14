using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Framework.Texts;

/// <summary>Reads and writes a <see cref="LocalizedText"/> as its object, for kits' generated JSON code.</summary>
public sealed class LocalizedTextJsonConverter : JsonConverter<LocalizedText>
{
    public override LocalizedText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return LocalizedText.Read(document.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, LocalizedText value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("key", value.Key);
        writer.WriteString("text", value.Text);
        if (value.Note != null)
        {
            writer.WriteString("note", value.Note);
        }

        writer.WriteEndObject();
    }
}
