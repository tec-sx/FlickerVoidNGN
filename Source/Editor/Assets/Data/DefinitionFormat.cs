using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Assets.Data;

/// <summary>Reads a definition file as the game's kind of its <c>type</c>, or of its extension when a kind claimed it, and writes it back with its <c>$schema</c> and <c>type</c> first.</summary>
public sealed class DefinitionFormat
{
    private const string TypeProperty = "type";
    private const string SchemaProperty = "$schema";

    private readonly DefinitionLibrary _definitions;
    private readonly string _path;
    private JsonTypeInfo? _typeInfo;
    private string _type = "";
    private bool _ownExtension;

    public DefinitionFormat(DefinitionLibrary definitions, string path)
    {
        _definitions = definitions;
        _path = path;
    }

    /// <summary>The name of the kind read last; empty before a file was read.</summary>
    public string Kind
    {
        get
        {
            return _type;
        }
    }

    /// <summary>The kind read last; throws before a file was read.</summary>
    public JsonTypeInfo TypeInfo
    {
        get
        {
            if (_typeInfo is null)
            {
                throw new InvalidOperationException("No definition was read yet.");
            }

            return _typeInfo;
        }
    }

    public object Read(JsonObject file)
    {
        string? type = null;
        JsonNode? node = file[TypeProperty];
        if (node is JsonValue value && value.TryGetValue(out string? text))
        {
            type = text;
        }

        bool own = false;
        if (type is null)
        {
            type = _definitions.FindKindByExtension(Path.GetExtension(_path));
            own = type is not null;
        }

        if (type is null)
        {
            throw new InvalidDataException(_path + " names no type.");
        }

        JsonTypeInfo? typeInfo = _definitions.GetJson(type);
        if (typeInfo is null)
        {
            throw new InvalidDataException(_path + " is a " + type + ", a kind the game does not declare.");
        }

        object? read;
        try
        {
            read = file.Deserialize(typeInfo);
        }
        catch (Exception exception) when (exception is JsonException || exception is KeyNotFoundException)
        {
            throw new InvalidDataException(_path + " can't be read: " + exception.Message, exception);
        }

        if (read is null)
        {
            throw new InvalidDataException(_path + " holds nothing.");
        }

        _typeInfo = typeInfo;
        _type = type;
        _ownExtension = own;
        return read;
    }

    public byte[] Write(object value, string? schema)
    {
        JsonNode? written = JsonSerializer.SerializeToNode(value, TypeInfo);
        JsonObject file = new JsonObject();
        if (schema is not null)
        {
            file[SchemaProperty] = schema;
        }

        if (!_ownExtension)
        {
            file[TypeProperty] = _type;
        }
        JsonObject? fields = written as JsonObject;
        if (fields is not null)
        {
            List<string> names = new List<string>();
            foreach (KeyValuePair<string, JsonNode?> field in fields)
            {
                names.Add(field.Key);
            }

            for (int i = 0; i < names.Count; i++)
            {
                if (_ownExtension && string.Equals(names[i], TypeProperty, StringComparison.Ordinal))
                {
                    fields.Remove(names[i]);
                    continue;
                }

                JsonNode? moved = fields[names[i]];
                fields.Remove(names[i]);
                file[names[i]] = moved;
            }
        }

        using MemoryStream stream = new MemoryStream();
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, options))
        {
            file.WriteTo(writer);
        }

        return stream.ToArray();
    }
}
