using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Graphics;

/// <summary>
/// What the graphics kinds share while reading and writing scenes: meshes named by their source (<c>Models/Cart.glb</c>, read from
/// its built <c>Models/Cart.slmodel</c>) and written back by the same name, materials by their files, and numbers, switches and
/// vectors each with its default when left out.
/// </summary>
internal sealed class GraphicsScenes
{
    private readonly ResourceManager _resources;
    private readonly Dictionary<Mesh, string> _sources = new Dictionary<Mesh, string>();
    private readonly List<Material> _materials = new List<Material>();

    public GraphicsScenes(ResourceManager resources)
    {
        _resources = resources;
    }

    /// <summary>The mesh the row names under <c>mesh</c>; false, with the problem told, when it names none or none is found.</summary>
    public bool TryReadMesh(FieldReader fields, SceneContext context, int index, out Mesh? mesh)
    {
        mesh = null;
        string source = fields.Text("mesh"u8, "");
        if (source.Length == 0)
        {
            context.Problem(index, "it names no mesh.");
            return false;
        }

        string built = MeshTable.GetBuiltPath(source);
        string? problem;
        if (!_resources.TryLoad<Mesh>(built, out mesh, out problem))
        {
            context.Problem(index, "its mesh " + source + " can't be read: " + problem);
            return false;
        }

        _sources.TryAdd(mesh!, source);
        return true;
    }

    /// <summary>The materials the row names under <c>materials</c>, a part each; one that can't be read leaves its part to the default.</summary>
    public Material[] ReadMaterials(JsonElement row, SceneContext context, int index)
    {
        JsonElement value;
        if (!row.TryGetProperty("materials"u8, out value) || value.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<Material>();
        }

        _materials.Clear();
        foreach (JsonElement item in value.EnumerateArray())
        {
            string? path = null;
            if (item.ValueKind == JsonValueKind.String)
            {
                path = item.GetString();
            }

            Material? material = null;
            string? problem = "it is not a path";
            if (path is not null && _resources.TryLoad<Material>(path, out material, out problem))
            {
                _materials.Add(material!);
                continue;
            }

            context.Problem(index, "a material can't be read (" + problem + "); its part draws with the default.");
            _materials.Add(null!);
        }

        return _materials.ToArray();
    }

    public void WriteMesh(Utf8JsonWriter writer, Mesh mesh)
    {
        string? source;
        if (!_sources.TryGetValue(mesh, out source))
        {
            source = mesh.Name;
        }

        writer.WriteString("mesh", source);
    }

    public static void WriteMaterials(Utf8JsonWriter writer, ReadOnlySpan<Material?> materials)
    {
        if (materials.Length == 0)
        {
            return;
        }

        writer.WriteStartArray("materials");
        for (int i = 0; i < materials.Length; i++)
        {
            Material? material = materials[i];
            if (material is null)
            {
                writer.WriteNullValue();
            }
            else
            {
                writer.WriteStringValue(material.Name);
            }
        }

        writer.WriteEndArray();
    }

    /// <summary>The layer under <c>layer</c>, the world's when left out; false, with the problem told, for one out of range.</summary>
    public static bool TryReadLayer(FieldReader fields, SceneContext context, int index, out int layer)
    {
        layer = fields.Int("layer"u8, RenderLayers.World);
        if ((uint)layer >= RenderLayers.Count)
        {
            context.Problem(index, "its layer is not a number from 0 to " + (RenderLayers.Count - 1) + ".");
            return false;
        }

        return true;
    }

    public static void WriteLayer(Utf8JsonWriter writer, int layer)
    {
        if (layer != RenderLayers.World)
        {
            writer.WriteNumber("layer", layer);
        }
    }

    public static void WriteVector(Utf8JsonWriter writer, string name, Vector3 value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }

    public static bool IsObject(JsonElement row, SceneContext context, int index, string kind)
    {
        if (row.ValueKind != JsonValueKind.Object)
        {
            context.Problem(index, "its " + kind + " is not an object.");
            return false;
        }

        return true;
    }
}
