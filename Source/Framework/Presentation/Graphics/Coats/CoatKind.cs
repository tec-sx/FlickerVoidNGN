using System;
using System.Text.Json;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Graphics.Coats;

/// <summary>
/// Coats in scene files, on the entity all that is painted hangs under: <c>"coat": { "file": "Scenes/Yard/House.slcoat", "layers":
/// [ "Materials/Moss.slmat", "Materials/Soot.slmat" ], "layer": 0 }</c>, the file as the editor's brush writes it, and the materials of its
/// layers, a later one over an earlier; an empty name keeps a layer's number and draws nothing. Not saved.
/// </summary>
internal sealed class CoatKind : ComponentKind
{
    public const string Key = "coat";

    private readonly CoatTable _coats;
    private readonly GraphicsScenes _scenes;
    private readonly ResourceManager _resources;

    public CoatKind(CoatTable coats, GraphicsScenes scenes, ResourceManager resources)
        : base(Key, 41)
    {
        _coats = coats;
        _scenes = scenes;
        _resources = resources;
        SetFiles("file", new string[] { Coat.Extension });
        SetFiles("layers", new string[] { ".slmat" });
        SetWhole("layer");
        SetDefaults("{ \"file\": \"\", \"layers\": [] }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);

            int layer;
            if (!GraphicsScenes.TryReadLayer(fields, context, i, out layer))
            {
                continue;
            }

            string file = fields.Text("file"u8, "");
            Coat? paint = null;
            string? problem;
            if (file.Length > 0 && !_resources.TryLoad<Coat>(file, out paint, out problem))
            {
                context.Problem(i, "its coat " + file + " can't be read: " + problem + " It wears no paint.");
            }

            Material?[] layers = ReadLayers(fields, context, i);
            CoatDescription coat = new CoatDescription(paint, file, layers);
            _coats.Add(entities[i], in coat);
            _coats.SetLayer(entities[i], layer);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        CoatDescription coat = _coats.Get(entity);
        writer.WriteStartObject();
        writer.WriteString("file", coat.File);
        GraphicsScenes.WriteMaterials(writer, "layers", coat.Layers);
        GraphicsScenes.WriteLayer(writer, _coats.GetLayer(entity));
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _coats.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _coats.Remove(entity);
    }

    // The Render Manager forgets destroyed entities in all its tables at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    private Material?[] ReadLayers(FieldReader fields, SceneContext context, int index)
    {
        JsonElement list;
        if (!fields.TryGetList("layers"u8, out list))
        {
            return Array.Empty<Material?>();
        }

        int count = list.GetArrayLength();
        if (count > Coat.MostLayers)
        {
            context.Problem(index, "its coat has " + count + " layers, and the most is " + Coat.MostLayers + "; those after are left out.");
            count = Coat.MostLayers;
        }

        Material?[] layers = new Material?[count];
        for (int layer = 0; layer < count; layer++)
        {
            JsonElement item = list[layer];
            bool isEmpty = item.ValueKind == JsonValueKind.Null || (item.ValueKind == JsonValueKind.String && item.ValueEquals(string.Empty));
            if (!isEmpty)
            {
                layers[layer] = _scenes.ReadMaterial(item, "its layer is not drawn", context, index);
            }
        }

        return layers;
    }
}
