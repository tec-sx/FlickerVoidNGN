using System;
using System.Buffers;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Straylight.Engine.Services.Resources;

/// <summary>
/// Reads and writes JSON through source-generated information, and lays JSON values over each other: the one place the engine
/// turns JSON text into objects.
/// </summary>
public static class JsonFiles
{
    private static readonly JsonReaderOptions ReaderOptions = CreateReaderOptions();
    private static readonly JsonWriterOptions WriterOptions = CreateWriterOptions();

    /// <summary>Reads a whole file, with comments and trailing commas allowed; a broken one throws with its path at the front of the message.</summary>
    public static T Read<T>(Stream file, JsonTypeInfo<T> typeInfo, string path)
    {
        byte[] bytes = ReadAll(file);
        ReadOnlySpan<byte> text = bytes;
        if (text.StartsWith(Utf8Bom))
        {
            text = text.Slice(Utf8Bom.Length);
        }

        return Read(text, typeInfo, path);
    }

    /// <summary>Reads JSON text already in memory, as <see cref="Read{T}(Stream, JsonTypeInfo{T}, string)"/> does.</summary>
    public static T Read<T>(ReadOnlySpan<byte> text, JsonTypeInfo<T> typeInfo, string path)
    {
        T? value;
        try
        {
            Utf8JsonReader reader = new Utf8JsonReader(text, ReaderOptions);
            value = JsonSerializer.Deserialize(ref reader, typeInfo);
        }
        catch (JsonException exception)
        {
            throw new ResourceException(path, path + ": " + exception.Message, exception);
        }

        if (value is null)
        {
            throw new ResourceException(path, path + ": the file holds null.", null);
        }

        return value;
    }

    /// <summary>Writes the value indented, as people read and edit the files.</summary>
    public static void Write<T>(Stream file, T value, JsonTypeInfo<T> typeInfo)
    {
        Utf8JsonWriter writer = new Utf8JsonWriter(file, WriterOptions);
        try
        {
            JsonSerializer.Serialize(writer, value, typeInfo);
        }
        finally
        {
            writer.Dispose();
        }
    }

    /// <summary><paramref name="over"/> laid on <paramref name="under"/>: objects merge property by property, anything else is replaced.</summary>
    public static JsonElement Merge(JsonElement under, JsonElement over)
    {
        ArrayBufferWriter<byte> buffer = new ArrayBufferWriter<byte>();
        Utf8JsonWriter writer = new Utf8JsonWriter(buffer);
        try
        {
            WriteMerged(writer, under, over);
        }
        finally
        {
            writer.Dispose();
        }

        return Parse(buffer);
    }

    /// <summary>The part of <paramref name="value"/> that differs from <paramref name="under"/>, or null when nothing does.</summary>
    public static JsonElement? Diff(JsonElement under, JsonElement value)
    {
        if (under.ValueKind != JsonValueKind.Object || value.ValueKind != JsonValueKind.Object)
        {
            if (JsonElement.DeepEquals(under, value))
            {
                return null;
            }

            return value;
        }

        ArrayBufferWriter<byte> buffer = new ArrayBufferWriter<byte>();
        bool differs = false;
        Utf8JsonWriter writer = new Utf8JsonWriter(buffer);
        try
        {
            writer.WriteStartObject();
            foreach (JsonProperty property in value.EnumerateObject())
            {
                JsonElement? changed = property.Value;
                JsonElement old;
                if (under.TryGetProperty(property.Name, out old))
                {
                    changed = Diff(old, property.Value);
                }

                if (changed.HasValue)
                {
                    writer.WritePropertyName(property.Name);
                    changed.Value.WriteTo(writer);
                    differs = true;
                }
            }

            writer.WriteEndObject();
        }
        finally
        {
            writer.Dispose();
        }

        if (!differs)
        {
            return null;
        }

        return Parse(buffer);
    }

    /// <summary>The mark some editors write at the start of UTF-8 text; the bytes live in the program's data, not on the heap.</summary>
    private static ReadOnlySpan<byte> Utf8Bom
    {
        get
        {
            return new byte[] { 0xEF, 0xBB, 0xBF };
        }
    }

    private static void WriteMerged(Utf8JsonWriter writer, JsonElement under, JsonElement over)
    {
        if (under.ValueKind != JsonValueKind.Object || over.ValueKind != JsonValueKind.Object)
        {
            over.WriteTo(writer);
            return;
        }

        writer.WriteStartObject();
        foreach (JsonProperty property in under.EnumerateObject())
        {
            writer.WritePropertyName(property.Name);
            JsonElement replacement;
            if (over.TryGetProperty(property.Name, out replacement))
            {
                WriteMerged(writer, property.Value, replacement);
            }
            else
            {
                property.Value.WriteTo(writer);
            }
        }

        foreach (JsonProperty property in over.EnumerateObject())
        {
            JsonElement existing;
            if (!under.TryGetProperty(property.Name, out existing))
            {
                property.WriteTo(writer);
            }
        }

        writer.WriteEndObject();
    }

    private static JsonElement Parse(ArrayBufferWriter<byte> buffer)
    {
        Utf8JsonReader reader = new Utf8JsonReader(buffer.WrittenSpan);
        return JsonElement.ParseValue(ref reader);
    }

    private static byte[] ReadAll(Stream file)
    {
        if (file.CanSeek)
        {
            long length = file.Length - file.Position;
            byte[] bytes = new byte[length];
            file.ReadExactly(bytes);
            return bytes;
        }

        MemoryStream copy = new MemoryStream();
        file.CopyTo(copy);
        return copy.ToArray();
    }

    private static JsonReaderOptions CreateReaderOptions()
    {
        JsonReaderOptions options = new JsonReaderOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }

    private static JsonWriterOptions CreateWriterOptions()
    {
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        return options;
    }
}
