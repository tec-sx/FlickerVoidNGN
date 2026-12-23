using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Moods;

namespace Straylight.Editor.Creations;

/// <summary>A creation's file being edited, as the fields it holds.</summary>
public sealed class CreationDocument : ContentDocument<JsonObject>
{
    private const string Schema = "$schema";

    public CreationDocument(UnsavedContent content, string path)
        : base(content, path, Read, Write)
    {
    }

    /// <summary>The file's fields, as edited.</summary>
    public JsonObject Fields
    {
        get { return Value; }
    }

    /// <summary>Puts other fields in the place of the file's, which keeps the schema it names.</summary>
    public void Replace(JsonObject fields)
    {
        JsonNode? schema = Value[Schema]?.DeepClone();
        Value.Clear();
        if (schema is not null)
        {
            Value[Schema] = schema;
        }

        foreach (KeyValuePair<string, JsonNode?> field in fields)
        {
            if (field.Key != Schema)
            {
                Value[field.Key] = field.Value?.DeepClone();
            }
        }
    }

    private static JsonObject Read(JsonObject file)
    {
        return file;
    }

    private static byte[] Write(JsonObject file, string? schema)
    {
        return MoodDocument.Write(file);
    }
}
