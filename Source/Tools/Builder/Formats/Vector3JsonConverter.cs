using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>Reads and writes a <see cref="Vector3"/> as <c>[x, y, z]</c>.</summary>
public sealed class Vector3JsonConverter : JsonConverter<Vector3>
{
    public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("A vector is an array of three numbers.");
        }

        Span<float> values = stackalloc float[3];
        for (int index = 0; index < 3; index++)
        {
            reader.Read();
            values[index] = reader.GetSingle();
        }

        reader.Read();
        if (reader.TokenType != JsonTokenType.EndArray)
        {
            throw new JsonException("A vector is an array of three numbers.");
        }

        return new Vector3(values);
    }

    public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }
}
