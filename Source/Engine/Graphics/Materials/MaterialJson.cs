using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Materials;

/// <summary>
/// Reads material, master and shader parameter files with <see cref="JsonDocument"/>: comments and trailing commas allowed, a name the
/// file kind does not know refused, as the content check refuses it.
/// </summary>
public static class MaterialJson
{
    private static readonly JsonDocumentOptions Options = CreateOptions();

    public static JsonDocument Parse(Stream file, string path)
    {
        try
        {
            return JsonDocument.Parse(file, Options);
        }
        catch (JsonException exception)
        {
            throw new ResourceException(path, path + ": " + exception.Message, exception);
        }
    }

    public static MaterialFile ReadMaterial(JsonElement root, string path)
    {
        RequireObject(root, path);
        MaterialFile material = new MaterialFile();
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (property.NameEquals("$schema"))
            {
                continue;
            }

            if (property.NameEquals("parent"))
            {
                material.Parent = ReadString(property.Value, path, "parent");
                continue;
            }

            if (property.NameEquals("parameters"))
            {
                RequireObject(property.Value, path);
                foreach (JsonProperty parameter in property.Value.EnumerateObject())
                {
                    JsonElement value = parameter.Value.Clone();
                    material.Parameters[parameter.Name] = value;
                }

                continue;
            }

            throw Unknown(path, property.Name);
        }

        return material;
    }

    public static MasterFile ReadMaster(JsonElement root, string path)
    {
        RequireObject(root, path);
        MasterFile master = new MasterFile();
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (property.NameEquals("$schema"))
            {
                continue;
            }

            if (property.NameEquals("shadingModel"))
            {
                string? name = ReadString(property.Value, path, "shadingModel");
                master.ShadingModel = ParseShadingModel(name, path);
                continue;
            }

            if (property.NameEquals("twoSided"))
            {
                master.TwoSided = property.Value.ValueKind == JsonValueKind.True;
                continue;
            }

            if (property.NameEquals("sways"))
            {
                master.Sways = property.Value.ValueKind == JsonValueKind.True;
                continue;
            }

            if (property.NameEquals("depthFirst"))
            {
                master.DepthFirst = property.Value.ValueKind == JsonValueKind.True;
                continue;
            }

            if (property.NameEquals("parameters"))
            {
                master.Parameters = ReadParameters(property.Value, path);
                continue;
            }

            throw Unknown(path, property.Name);
        }

        return master;
    }

    public static ShaderParameters ReadShaderParameters(JsonElement root, string path)
    {
        RequireObject(root, path);
        ShaderParameters parameters = new ShaderParameters();
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (property.NameEquals("$schema"))
            {
                continue;
            }

            if (property.NameEquals("parameters"))
            {
                parameters.Parameters = ReadParameters(property.Value, path);
                continue;
            }

            throw Unknown(path, property.Name);
        }

        return parameters;
    }

    private static List<ShaderParameter> ReadParameters(JsonElement array, string path)
    {
        if (array.ValueKind != JsonValueKind.Array)
        {
            throw new ResourceException(path, path + ": parameters is a list.", null);
        }

        List<ShaderParameter> parameters = new List<ShaderParameter>();
        foreach (JsonElement item in array.EnumerateArray())
        {
            RequireObject(item, path);
            ShaderParameter parameter = new ShaderParameter();
            foreach (JsonProperty property in item.EnumerateObject())
            {
                if (property.NameEquals("name"))
                {
                    string? name = ReadString(property.Value, path, "name");
                    if (name == null)
                    {
                        name = "";
                    }

                    parameter.Name = name;
                }
                else if (property.NameEquals("type"))
                {
                    string? type = ReadString(property.Value, path, "type");
                    parameter.Type = ParseType(type, path);
                }
                else if (property.NameEquals("default"))
                {
                    parameter.Default = property.Value.Clone();
                }
                else if (property.NameEquals("minimum"))
                {
                    parameter.Minimum = ReadNumber(property.Value, path, "minimum");
                }
                else if (property.NameEquals("maximum"))
                {
                    parameter.Maximum = ReadNumber(property.Value, path, "maximum");
                }
                else if (property.NameEquals("components"))
                {
                    // Written by the content build beside the type it follows from.
                }
                else
                {
                    throw Unknown(path, property.Name);
                }
            }

            if (parameter.Name.Length == 0)
            {
                throw new ResourceException(path, path + ": a parameter has no name.", null);
            }

            parameters.Add(parameter);
        }

        return parameters;
    }

    private static ShaderParameterType ParseType(string? type, string path)
    {
        if (string.Equals(type, "float", StringComparison.OrdinalIgnoreCase))
        {
            return ShaderParameterType.Float;
        }

        if (string.Equals(type, "color", StringComparison.OrdinalIgnoreCase))
        {
            return ShaderParameterType.Color;
        }

        if (string.Equals(type, "texture", StringComparison.OrdinalIgnoreCase))
        {
            return ShaderParameterType.Texture;
        }

        throw new ResourceException(path, path + ": a parameter's type is float, color or texture, not " + type + ".", null);
    }

    private static ShadingModel ParseShadingModel(string? name, string path)
    {
        if (string.Equals(name, "Painted", StringComparison.OrdinalIgnoreCase))
        {
            return ShadingModel.Painted;
        }

        if (string.Equals(name, "Metal", StringComparison.OrdinalIgnoreCase))
        {
            return ShadingModel.Metal;
        }

        if (string.Equals(name, "Glow", StringComparison.OrdinalIgnoreCase))
        {
            return ShadingModel.Glow;
        }

        if (string.Equals(name, "Skin", StringComparison.OrdinalIgnoreCase))
        {
            return ShadingModel.Skin;
        }

        if (string.Equals(name, "Glass", StringComparison.OrdinalIgnoreCase))
        {
            return ShadingModel.Glass;
        }

        throw new ResourceException(path, path + ": no shading model is named " + name + ".", null);
    }

    private static string? ReadString(JsonElement value, string path, string name)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new ResourceException(path, path + ": " + name + " is text.", null);
        }

        return value.GetString();
    }

    private static float? ReadNumber(JsonElement value, string path, string name)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number)
        {
            throw new ResourceException(path, path + ": " + name + " is a number.", null);
        }

        return value.GetSingle();
    }

    private static void RequireObject(JsonElement value, string path)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ResourceException(path, path + ": an object was expected.", null);
        }
    }

    private static ResourceException Unknown(string path, string name)
    {
        return new ResourceException(path, path + ": '" + name + "' is not a property of this kind of file.", null);
    }

    private static JsonDocumentOptions CreateOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }
}
