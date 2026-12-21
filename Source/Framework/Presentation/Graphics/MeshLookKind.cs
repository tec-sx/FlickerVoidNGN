using System;
using System.Text.Json;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Reading;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Graphics;

/// <summary>
/// Looks in scene files: <c>"meshLook": { "mesh": "Models/Cart.glb", "materials": [ "Materials/Wood.slmat" ], "flags": [ "uncut" ],
/// "visible": true, "layer": 0 }</c>, everything but the mesh left out at will; an animated entity's look may leave the mesh out too
/// and takes its animator's model. Flags are <c>shadowOnly</c>, <c>outlineOnly</c>, <c>uncut</c>, <c>greyed</c> and
/// <c>instancedSkin</c>. Saves keep the looks hidden or shown since they were read.
/// </summary>
internal sealed class MeshLookKind : ComponentKind
{
    public const string Key = "meshLook";

    private static readonly string[] FlagNames = new string[] { "shadowOnly", "outlineOnly", "uncut", "greyed", "", "instancedSkin" };

    private readonly RenderManager _graphics;
    private readonly GraphicsScenes _scenes;
    private readonly AnimatorTable _animators;

    public MeshLookKind(RenderManager graphics, GraphicsScenes scenes, AnimatorTable animators)
        : base(Key, 40)
    {
        _graphics = graphics;
        _scenes = scenes;
        _animators = animators;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        MeshLookTable looks = _graphics.Meshes;
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (!GraphicsScenes.IsObject(row, context, i, "look"))
            {
                continue;
            }

            FieldReader fields = FieldReader.ForRow(row, this, context, i);

            int layer;
            if (!GraphicsScenes.TryReadLayer(fields, context, i, out layer))
            {
                continue;
            }

            MeshFlags flags = ReadFlags(row, context, i);
            Material[] materials = _scenes.ReadMaterials(row, context, i);
            Entity entity = entities[i];
            bool namesMesh = NamesMesh(row);
            if (!namesMesh && _animators.Has(entity))
            {
                looks.AddForAnimator(entity, materials, flags);
            }
            else
            {
                Mesh? mesh;
                if (!_scenes.TryReadMesh(fields, context, i, out mesh))
                {
                    continue;
                }

                looks.Add(entity, mesh!, materials, flags);
            }

            if (!fields.Switch("visible"u8, true))
            {
                looks.SetVisible(entity, false);
            }

            looks.SetLayer(entity, layer);
            looks.ClearChanged(entity);
        }
    }

    // An empty name is no mesh, as tools write it for a look still to be filled.
    private static bool NamesMesh(JsonElement row)
    {
        JsonElement mesh;
        if (!row.TryGetProperty("mesh"u8, out mesh))
        {
            return false;
        }

        if (mesh.ValueKind != JsonValueKind.String)
        {
            return true;
        }

        string? name = mesh.GetString();
        return name is not null && name.Length > 0;
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        MeshLookTable looks = _graphics.Meshes;
        writer.WriteStartObject();
        Mesh? mesh = looks.GetMesh(entity);
        if (mesh is not null && !looks.ComesFromAnimator(entity))
        {
            _scenes.WriteMesh(writer, mesh);
        }

        GraphicsScenes.WriteMaterials(writer, looks.GetMaterials(entity));
        MeshFlags flags = looks.GetFlags(entity);
        if (flags != MeshFlags.None)
        {
            writer.WriteStartArray("flags");
            for (int bit = 0; bit < FlagNames.Length; bit++)
            {
                if (((int)flags & (1 << bit)) != 0 && FlagNames[bit].Length > 0)
                {
                    writer.WriteStringValue(FlagNames[bit]);
                }
            }

            writer.WriteEndArray();
        }

        if (!looks.IsVisible(entity))
        {
            writer.WriteBoolean("visible", false);
        }

        GraphicsScenes.WriteLayer(writer, looks.GetLayer(entity));
        writer.WriteEndObject();
    }

    // A look another table owns, such as a solid's, is written by that table's kind.
    public override bool Has(Entity entity)
    {
        MeshLookTable looks = _graphics.Meshes;
        return looks.Has(entity) && !looks.IsOwned(entity);
    }

    public override void Remove(Entity entity)
    {
        _graphics.Meshes.Remove(entity);
    }

    // The Render Manager forgets destroyed entities in all its tables at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        MeshLookTable looks = _graphics.Meshes;
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!looks.Has(entity) || !looks.WasChanged(entity))
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write(looks.IsVisible(entity));
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        MeshLookTable looks = _graphics.Meshes;
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            bool visible = reader.ReadBool();
            Entity entity = names.Find(id);
            if (!entity.IsNone && looks.Has(entity))
            {
                looks.SetVisible(entity, visible);
            }
        }
    }

    private static MeshFlags ReadFlags(JsonElement row, SceneContext context, int index)
    {
        JsonElement value;
        if (!row.TryGetProperty("flags"u8, out value) || value.ValueKind != JsonValueKind.Array)
        {
            return MeshFlags.None;
        }

        MeshFlags flags = MeshFlags.None;
        foreach (JsonElement item in value.EnumerateArray())
        {
            string? name = null;
            if (item.ValueKind == JsonValueKind.String)
            {
                name = item.GetString();
            }

            int bit = -1;
            for (int i = 0; i < FlagNames.Length; i++)
            {
                if (FlagNames[i].Length > 0 && string.Equals(FlagNames[i], name, StringComparison.Ordinal))
                {
                    bit = i;
                }
            }

            if (bit < 0)
            {
                context.Problem(index, "its look's flag " + name + " is none of shadowOnly, outlineOnly, uncut, greyed and instancedSkin.");
                continue;
            }

            flags |= (MeshFlags)(1 << bit);
        }

        return flags;
    }
}
