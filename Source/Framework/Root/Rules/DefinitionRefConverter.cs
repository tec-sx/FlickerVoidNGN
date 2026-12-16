using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Framework.Rules;

/// <summary>Reads a <see cref="DefinitionRef{T}"/> as the id's name and keeps it for the library to find; writes the name back.</summary>
public sealed class DefinitionRefConverter<T> : JsonConverter<DefinitionRef<T>> where T : Definition
{
    private readonly DefinitionLibrary _library;
    private readonly TagRegistry _tags;

    public DefinitionRefConverter(DefinitionLibrary library, TagRegistry tags)
    {
        _library = library;
        _tags = tags;
    }

    public override DefinitionRef<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        DefinitionRef<T> reference = new DefinitionRef<T>();
        string? name = reader.GetString();
        if (!string.IsNullOrEmpty(name))
        {
            reference.Id = _tags.Get(name);
        }

        _library.AddPending(reference);
        return reference;
    }

    public override void Write(Utf8JsonWriter writer, DefinitionRef<T> value, JsonSerializerOptions options)
    {
        if (value.Id.IsNone)
        {
            writer.WriteStringValue(string.Empty);
            return;
        }

        writer.WriteStringValue(_tags.GetName(value.Id));
    }
}
