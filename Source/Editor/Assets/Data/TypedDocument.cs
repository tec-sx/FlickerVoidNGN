using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Music.Files;

namespace Straylight.Editor.Assets.Data;

/// <summary>
/// A content file of a kind the editor reads itself, as the old editor's data types did: a sound (<c>.slsound</c>) or a mix
/// (<c>.slmix</c>), edited in place in the Data tab as an object of its type and written back the same way, its <c>$schema</c> first.
/// </summary>
public sealed class TypedDocument : ContentDocument<object>
{
    private TypedDocument(UnsavedContent content, string path, TypedFormat format)
        : base(content, path, format.Read, format.Write)
    {
        TypeInfo = format.TypeInfo;
    }

    public object Asset
    {
        get { return Value; }
    }

    /// <summary>The file's type, which the form's fields follow.</summary>
    public JsonTypeInfo TypeInfo { get; }

    /// <summary>The file as an object of its type; null for a file of no type the editor reads itself, and throws <see cref="InvalidDataException"/> when it can't be read.</summary>
    public static TypedDocument? Open(UnsavedContent content, string path)
    {
        JsonTypeInfo? typeInfo = FindType(path);
        if (typeInfo is null)
        {
            return null;
        }

        TypedFormat format = new TypedFormat(typeInfo, path);
        return new TypedDocument(content, path, format);
    }

    /// <summary>The type the editor reads a file of the path's extension as, or null for none.</summary>
    public static JsonTypeInfo? FindType(string path)
    {
        if (path.EndsWith(SoundFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return MusicFiles.Options.GetTypeInfo(typeof(SoundFile));
        }

        if (path.EndsWith(MixSet.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return MusicFiles.Options.GetTypeInfo(typeof(MixSet));
        }

        return null;
    }

    /// <summary>Reads the file's JSON as the type and writes the object back with the schema the file named.</summary>
    private sealed class TypedFormat
    {
        private const string SchemaProperty = "$schema";

        private readonly string _path;

        public TypedFormat(JsonTypeInfo typeInfo, string path)
        {
            TypeInfo = typeInfo;
            _path = path;
        }

        public JsonTypeInfo TypeInfo { get; }

        public object Read(JsonObject file)
        {
            file.Remove(SchemaProperty);
            object? read;
            try
            {
                read = file.Deserialize(TypeInfo);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException(_path + " can't be read: " + exception.Message, exception);
            }

            if (read is null)
            {
                throw new InvalidDataException(_path + " holds nothing.");
            }

            return read;
        }

        public byte[] Write(object value, string? schema)
        {
            JsonNode? node = JsonSerializer.SerializeToNode(value, TypeInfo);
            JsonObject written = new JsonObject();
            if (schema is not null)
            {
                written[SchemaProperty] = schema;
            }

            JsonObject? fields = node as JsonObject;
            if (fields is not null)
            {
                List<string> names = new List<string>();
                foreach (KeyValuePair<string, JsonNode?> field in fields)
                {
                    names.Add(field.Key);
                }

                for (int i = 0; i < names.Count; i++)
                {
                    JsonNode? moved = fields[names[i]];
                    fields.Remove(names[i]);
                    written[names[i]] = moved;
                }
            }

            JsonWriterOptions options = new JsonWriterOptions();
            options.Indented = true;
            using MemoryStream stream = new MemoryStream();
            using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, options))
            {
                written.WriteTo(writer);
            }

            return stream.ToArray();
        }
    }
}
