using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Framework.Rules;

/// <summary>Reads and writes a <see cref="Tag"/> by its name, for kits' generated JSON code; files never hold a tag's number.</summary>
public sealed class TagJsonConverter : JsonConverter<Tag>, INamedValues
{
    private readonly TagRegistry _tags;

    public TagJsonConverter(TagRegistry tags)
    {
        _tags = tags;
    }

    public override Tag Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        string? name = reader.GetString();
        if (string.IsNullOrEmpty(name))
        {
            return Tag.None;
        }

        return _tags.Get(name);
    }

    public override void Write(Utf8JsonWriter writer, Tag value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(_tags.GetName(value));
    }

    public void AddNames(List<string> into)
    {
        for (int i = 1; i <= _tags.Count; i++)
        {
            into.Add(_tags.GetName(new Tag(i)));
        }
    }

    public string GetTitle(Tag id)
    {
        return _tags.GetName(id);
    }
}
