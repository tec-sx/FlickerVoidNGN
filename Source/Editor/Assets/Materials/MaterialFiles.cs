using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Assets.Materials;

/// <summary>
/// Reads material, master and shader parameter files as the engine reads them, and writes a material back as JSON; a file that can't
/// be read throws <see cref="InvalidDataException"/>.
/// </summary>
public static class MaterialFiles
{
    private static readonly JsonWriterOptions WriterOptions = CreateWriterOptions();

    public static MaterialFile ReadMaterial(byte[] contents, string path)
    {
        using JsonDocument document = Parse(contents, path);
        try
        {
            return MaterialJson.ReadMaterial(document.RootElement, path);
        }
        catch (ResourceException exception)
        {
            throw new InvalidDataException(exception.Message, exception);
        }
    }

    public static MasterFile ReadMaster(byte[] contents, string path)
    {
        using JsonDocument document = Parse(contents, path);
        try
        {
            return MaterialJson.ReadMaster(document.RootElement, path);
        }
        catch (ResourceException exception)
        {
            throw new InvalidDataException(exception.Message, exception);
        }
    }

    /// <summary>The parameters of a shader's built <c>.slparams</c> file, or of its <c>.slshader</c>, which declares them the same way.</summary>
    public static List<ShaderParameter> ReadParameters(byte[] contents, string path)
    {
        using JsonDocument document = Parse(contents, path);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException(path + ": an object was expected.");
        }

        JsonElement parameters;
        if (!root.TryGetProperty("parameters"u8, out parameters))
        {
            return new List<ShaderParameter>();
        }

        // Read as a master, which declares parameters as a shader does and refuses the same names.
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WritePropertyName("parameters");
            parameters.WriteTo(writer);
            writer.WriteEndObject();
        }

        byte[] master = stream.ToArray();
        MasterFile read = ReadMaster(master, path);
        return read.Parameters;
    }

    /// <summary>The material as its file: the parent when it has one, then its values by name.</summary>
    public static byte[] Write(MaterialFile material)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartObject();
            if (material.Parent != null)
            {
                writer.WriteString("parent", material.Parent);
            }

            writer.WritePropertyName("parameters");
            writer.WriteStartObject();
            foreach (KeyValuePair<string, JsonElement> parameter in material.Parameters)
            {
                writer.WritePropertyName(parameter.Key);
                parameter.Value.WriteTo(writer);
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static JsonDocument Parse(byte[] contents, string path)
    {
        using MemoryStream stream = new MemoryStream(contents, false);
        try
        {
            return MaterialJson.Parse(stream, path);
        }
        catch (ResourceException exception)
        {
            throw new InvalidDataException(exception.Message, exception);
        }
    }

    private static JsonWriterOptions CreateWriterOptions()
    {
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        return options;
    }
}
