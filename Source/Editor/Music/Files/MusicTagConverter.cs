using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Editor.Music.Files;

/// <summary>A tag as files write it: its name.</summary>
public sealed class MusicTagConverter : JsonConverter<Tag>
{
    public override Tag Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        string? name = reader.GetString();
        if (string.IsNullOrEmpty(name))
        {
            return Tag.None;
        }

        return new Tag(name);
    }

    public override void Write(Utf8JsonWriter writer, Tag value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Name);
    }
}
