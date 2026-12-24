using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Framework.Rules;

/// <summary>Reads a <see cref="DefinitionRef{T}"/> as the id's name and keeps it for the library to find; writes the name back.</summary>
public sealed class DefinitionRefConverter<T> : JsonConverter<DefinitionRef<T>>, INamedValues where T : Definition
{
    private readonly DefinitionLibrary _library;

    public DefinitionRefConverter(DefinitionLibrary library)
    {
        _library = library;
    }

    public override DefinitionRef<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        DefinitionRef<T> reference = new DefinitionRef<T>();
        string? name = reader.GetString();
        if (!string.IsNullOrEmpty(name))
        {
            reference.Id = _library.Tags.Get(name);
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

        writer.WriteStringValue(_library.Tags.GetName(value.Id));
    }

    public void AddNames(List<string> into)
    {
        ReadOnlySpan<T> definitions = _library.All<T>();
        for (int i = 0; i < definitions.Length; i++)
        {
            into.Add(_library.Tags.GetName(definitions[i].Id));
        }
    }

    public string GetTitle(Tag id)
    {
        Definition? named;
        if (_library.TryGet(id, out named) && named!.Name.Text.Length > 0)
        {
            return named.Name.Text;
        }

        return _library.Tags.GetName(id);
    }
}
