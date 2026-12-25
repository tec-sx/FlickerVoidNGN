using System;
using System.Collections.Generic;
using System.Text.Json;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Materials;

/// <summary>
/// The bytes a material's shaders read, as 32-bit values: the scene shader's parameters in declared order (a texture as the bindless
/// indices of its image and its relief, <see cref="NoTexture"/> when unset), then the master's shading model and the four values the
/// model reads, then the master's own parameters; an HLSL struct of the same fields loads them from a <c>ByteAddressBuffer</c>.
/// </summary>
public static class MaterialLayout
{
    /// <summary>The index of an unset texture, the shaders' <c>None</c>.</summary>
    public const uint NoTexture = uint.MaxValue;

    /// <summary>The values after the scene shader's: the shading model and the four values it reads.</summary>
    public const int ModelValues = 5;

    /// <summary>How many 32-bit values the parameters take.</summary>
    public static int CountValues(List<ShaderParameter> parameters)
    {
        int count = 0;
        for (int index = 0; index < parameters.Count; index++)
        {
            count += parameters[index].Components;
        }

        return count;
    }

    /// <summary>The place of a parameter's first value among them, or -1 when none has the name.</summary>
    public static int FindPlace(List<ShaderParameter> parameters, string name)
    {
        int place = 0;
        for (int index = 0; index < parameters.Count; index++)
        {
            if (parameters[index].Name == name)
            {
                return place;
            }

            place += parameters[index].Components;
        }

        return -1;
    }

    /// <summary>The names of the master's parameters a shading model reads, in the order they fill its four values.</summary>
    public static string[] GetModelValues(ShadingModel model)
    {
        switch (model)
        {
            case ShadingModel.Metal:
                return new string[] { "metalness" };
            case ShadingModel.Glow:
                return new string[] { "glow", "lit" };
            case ShadingModel.Skin:
                return new string[] { "scatter", "scatterWidth" };
            case ShadingModel.Glass:
                return new string[] { "bend", "frost" };
            default:
                return Array.Empty<string>();
        }
    }

    /// <summary>
    /// A material's values, its texture parameters filled from <paramref name="textures"/> in the order they come (two values each,
    /// image and relief); <paramref name="material"/> null packs the defaults. Throws when the material names a parameter neither
    /// declares or gives a value of the wrong shape.
    /// </summary>
    public static uint[] Pack(List<ShaderParameter> scene, MasterFile? master, MaterialFile? material, ReadOnlySpan<uint> textures)
    {
        List<ShaderParameter> own = new List<ShaderParameter>();
        ShadingModel model = ShadingModel.Painted;
        if (master != null)
        {
            own = master.Parameters;
            model = master.ShadingModel;
        }

        if (material != null)
        {
            CheckNames(scene, own, material);
        }

        int count = CountValues(scene) + ModelValues + CountValues(own);
        uint[] values = new uint[count];
        int at = 0;
        int texture = 0;
        AddValues(values, ref at, scene, material, textures, ref texture);
        values[at] = (uint)model;
        at++;
        string[] modelNames = GetModelValues(model);
        for (int index = 0; index < 4; index++)
        {
            values[at + index] = 0;
        }

        int modelAt = at;
        for (int index = 0; index < modelNames.Length; index++)
        {
            ShaderParameter? declared = Find(own, modelNames[index]);
            if (declared == null || declared.Type == ShaderParameterType.Texture)
            {
                modelAt++;
                continue;
            }

            JsonElement value = GetValue(declared, material);
            int room = at + 4 - modelAt;
            int components = Math.Min(declared.Components, room);
            WriteNumbers(values, ref modelAt, declared, value, components);
        }

        at += 4;
        AddValues(values, ref at, own, material, textures, ref texture);
        return values;
    }

    /// <summary>The texture paths a material's texture parameters name, in the order <see cref="Pack"/> takes their indices; null where none is set.</summary>
    public static List<string?> GetTexturePaths(List<ShaderParameter> scene, MasterFile? master, MaterialFile? material)
    {
        List<string?> paths = new List<string?>();
        AddTexturePaths(paths, scene, material);
        if (master != null)
        {
            AddTexturePaths(paths, master.Parameters, material);
        }

        return paths;
    }

    private static void AddTexturePaths(List<string?> paths, List<ShaderParameter> parameters, MaterialFile? material)
    {
        for (int index = 0; index < parameters.Count; index++)
        {
            ShaderParameter parameter = parameters[index];
            if (parameter.Type != ShaderParameterType.Texture)
            {
                continue;
            }

            JsonElement value = GetValue(parameter, material);
            if (value.ValueKind == JsonValueKind.Undefined || value.ValueKind == JsonValueKind.Null)
            {
                paths.Add(null);
                continue;
            }

            if (value.ValueKind != JsonValueKind.String)
            {
                throw new FormatException("The material parameter '" + parameter.Name + "' needs a texture's path.");
            }

            string? path = value.GetString();
            if (string.IsNullOrEmpty(path))
            {
                paths.Add(null);
                continue;
            }

            paths.Add(path);
        }
    }

    private static void AddValues(uint[] values, ref int at, List<ShaderParameter> parameters, MaterialFile? material, ReadOnlySpan<uint> textures, ref int texture)
    {
        for (int index = 0; index < parameters.Count; index++)
        {
            ShaderParameter parameter = parameters[index];
            if (parameter.Type == ShaderParameterType.Texture)
            {
                uint image = NoTexture;
                uint relief = NoTexture;
                if (texture * 2 + 1 < textures.Length)
                {
                    image = textures[texture * 2];
                    relief = textures[texture * 2 + 1];
                }

                texture++;
                values[at] = image;
                values[at + 1] = relief;
                at += 2;
                continue;
            }

            JsonElement value = GetValue(parameter, material);
            WriteNumbers(values, ref at, parameter, value, parameter.Components);
        }
    }

    private static void WriteNumbers(uint[] values, ref int at, ShaderParameter parameter, JsonElement value, int components)
    {
        if (value.ValueKind == JsonValueKind.Number && components == 1)
        {
            float number = ReadFinite(parameter, value);
            values[at] = BitConverter.SingleToUInt32Bits(number);
            at++;
            return;
        }

        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != parameter.Components)
        {
            throw new FormatException("The material parameter '" + parameter.Name + "' needs " + parameter.Components + " number(s).");
        }

        int written = 0;
        foreach (JsonElement component in value.EnumerateArray())
        {
            if (written == components)
            {
                break;
            }

            float number = ReadFinite(parameter, component);
            values[at] = BitConverter.SingleToUInt32Bits(number);
            at++;
            written++;
        }
    }

    // A value's kind is asked before it is read, and a number a float can't hold (1e60 reads as infinity) is refused, so no
    // text, switch or infinity reaches the buffer a shader reads.
    private static float ReadFinite(ShaderParameter parameter, JsonElement value)
    {
        float number = 0;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetSingle(out number) || !Finite.Is(number))
        {
            throw new FormatException("The material parameter '" + parameter.Name + "' needs " + parameter.Components + " number(s) a float holds.");
        }

        return number;
    }

    private static JsonElement GetValue(ShaderParameter parameter, MaterialFile? material)
    {
        JsonElement set;
        if (material != null && material.Parameters.TryGetValue(parameter.Name, out set))
        {
            return set;
        }

        return parameter.Default;
    }

    private static ShaderParameter? Find(List<ShaderParameter> parameters, string name)
    {
        for (int index = 0; index < parameters.Count; index++)
        {
            if (parameters[index].Name == name)
            {
                return parameters[index];
            }
        }

        return null;
    }

    private static void CheckNames(List<ShaderParameter> scene, List<ShaderParameter> own, MaterialFile material)
    {
        foreach (KeyValuePair<string, JsonElement> pair in material.Parameters)
        {
            if (Find(scene, pair.Key) == null && Find(own, pair.Key) == null)
            {
                throw new FormatException("The shader has no material parameter named '" + pair.Key + "'.");
            }
        }
    }
}
