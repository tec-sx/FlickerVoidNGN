using System;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Setups.Files;

/// <summary>Writes and reads the values animation files hold as one JSON value: vectors and rotations as numbers, tags by name.</summary>
public sealed class SetupValueConverter : JsonConverterFactory
{
    private readonly TagRegistry? _tags;

    public SetupValueConverter(TagRegistry? tags)
    {
        _tags = tags;
    }

    public override bool CanConvert(Type typeToConvert)
    {
        return typeToConvert == typeof(Vector2) || typeToConvert == typeof(Vector3) || typeToConvert == typeof(Vector4)
            || typeToConvert == typeof(Quaternion) || typeToConvert == typeof(Tag);
    }

    public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeToConvert == typeof(Tag))
        {
            return new TagConverter(_tags);
        }

        if (typeToConvert == typeof(Vector2))
        {
            return new Vector2Converter();
        }

        if (typeToConvert == typeof(Vector3))
        {
            return new Vector3Converter();
        }

        if (typeToConvert == typeof(Vector4))
        {
            return new Vector4Converter();
        }

        return new QuaternionConverter();
    }

    private static void ReadNumbers(ref Utf8JsonReader reader, scoped Span<float> numbers)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected an array of numbers.");
        }

        int at = 0;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (at < numbers.Length)
            {
                numbers[at] = reader.GetSingle();
            }

            at++;
        }
    }

    private static void WriteNumbers(Utf8JsonWriter writer, ReadOnlySpan<float> numbers)
    {
        writer.WriteStartArray();
        for (int index = 0; index < numbers.Length; index++)
        {
            writer.WriteNumberValue(numbers[index]);
        }

        writer.WriteEndArray();
    }

    private sealed class Vector2Converter : JsonConverter<Vector2>
    {
        public override Vector2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            Span<float> numbers = stackalloc float[2];
            ReadNumbers(ref reader, numbers);
            return new Vector2(numbers[0], numbers[1]);
        }

        public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options)
        {
            Span<float> numbers = stackalloc float[] { value.X, value.Y };
            WriteNumbers(writer, numbers);
        }
    }

    private sealed class Vector3Converter : JsonConverter<Vector3>
    {
        public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            Span<float> numbers = stackalloc float[3];
            ReadNumbers(ref reader, numbers);
            return new Vector3(numbers[0], numbers[1], numbers[2]);
        }

        public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
        {
            Span<float> numbers = stackalloc float[] { value.X, value.Y, value.Z };
            WriteNumbers(writer, numbers);
        }
    }

    private sealed class Vector4Converter : JsonConverter<Vector4>
    {
        public override Vector4 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            Span<float> numbers = stackalloc float[4];
            ReadNumbers(ref reader, numbers);
            return new Vector4(numbers[0], numbers[1], numbers[2], numbers[3]);
        }

        public override void Write(Utf8JsonWriter writer, Vector4 value, JsonSerializerOptions options)
        {
            Span<float> numbers = stackalloc float[] { value.X, value.Y, value.Z, value.W };
            WriteNumbers(writer, numbers);
        }
    }

    private sealed class QuaternionConverter : JsonConverter<Quaternion>
    {
        public override Quaternion Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            Span<float> numbers = stackalloc float[4];
            ReadNumbers(ref reader, numbers);
            return new Quaternion(numbers[0], numbers[1], numbers[2], numbers[3]);
        }

        public override void Write(Utf8JsonWriter writer, Quaternion value, JsonSerializerOptions options)
        {
            Span<float> numbers = stackalloc float[] { value.X, value.Y, value.Z, value.W };
            WriteNumbers(writer, numbers);
        }
    }

    private sealed class TagConverter : JsonConverter<Tag>
    {
        private readonly TagRegistry? _tags;

        public TagConverter(TagRegistry? tags)
        {
            _tags = tags;
        }

        public override Tag Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            string text = reader.GetString() ?? "";
            Tag tag;
            if (text.Length == 0 || _tags is null || !_tags.TryGet(text, out tag))
            {
                return Tag.None;
            }

            return tag;
        }

        public override void Write(Utf8JsonWriter writer, Tag value, JsonSerializerOptions options)
        {
            if (value.IsNone || _tags is null)
            {
                writer.WriteStringValue("");
                return;
            }

            writer.WriteStringValue(_tags.GetName(value));
        }
    }
}
