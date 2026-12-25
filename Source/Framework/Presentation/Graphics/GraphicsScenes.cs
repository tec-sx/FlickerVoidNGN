using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Graphics;

/// <summary>
/// What the graphics kinds share while reading and writing scenes: meshes named by their source (<c>Models/Cart.glb</c>, read from
/// its built <c>Models/Cart.slmodel</c>) and written back by the same name, materials by their files, and numbers, switches and
/// vectors each with its default when left out.
/// </summary>
internal sealed class GraphicsScenes
{
    private readonly ResourceManager _resources;

    /// <summary>What each mesh is named by in scenes, for as long as the mesh is kept.</summary>
    private readonly ConditionalWeakTable<Mesh, string> _sources = new ConditionalWeakTable<Mesh, string>();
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
    public Material[] ReadMaterials(FieldReader fields, SceneContext context, int index)
    {
        JsonElement value;
        if (!fields.TryGetList("materials"u8, out value))
        {
            return Array.Empty<Material>();
        }

        _materials.Clear();
        foreach (JsonElement item in value.EnumerateArray())
        {
            Material? material = ReadMaterial(item, "its part draws with the default", context, index);
            _materials.Add(material!);
        }

        return _materials.ToArray();
    }

    /// <summary>The material one item of a list names; null, with the problem and what comes of it told, for one that can't be read.</summary>
    public Material? ReadMaterial(JsonElement item, string outcome, SceneContext context, int index)
    {
        string? path = null;
        if (item.ValueKind == JsonValueKind.String)
        {
            path = item.GetString();
        }

        Material? material = null;
        string? problem = "it is not a path";
        if (path is null || !_resources.TryLoad<Material>(path, out material, out problem))
        {
            context.Problem(index, "a material can't be read (" + problem + "); " + outcome + ".");
            return null;
        }

        return material;
    }

    /// <summary>The material the row names under <c>material</c>; null, for the default, when it names none or, with the problem told, one that can't be read.</summary>
    public Material? ReadMaterial(FieldReader fields, SceneContext context, int index)
    {
        string path = fields.Text("material"u8, "");
        if (path.Length == 0)
        {
            return null;
        }

        Material? material;
        string? problem;
        if (!_resources.TryLoad<Material>(path, out material, out problem))
        {
            context.Problem(index, "its material " + path + " can't be read: " + problem + " It draws with the default.");
            return null;
        }

        return material;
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

    public static void WriteMaterials(Utf8JsonWriter writer, string key, ReadOnlySpan<Material?> materials)
    {
        if (materials.Length == 0)
        {
            return;
        }

        writer.WriteStartArray(key);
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
}
