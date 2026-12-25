using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Graphics.Materials;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Graphics.Volumes;

/// <summary>
/// Decals in scene files, on an entity with a <c>volume</c> whose box they fill: <c>"decal": { "material": "Materials/Puddle.slmat",
/// "opacity": 1, "order": 0, "tiling": [1, 1], "layer": 0 }</c>, everything left out at will; one without a material shows the default.
/// Saves keep the opacity of those it was set for since they were read.
/// </summary>
internal sealed class DecalKind : ComponentKind
{
    public const string Key = "decal";

    // The furthest an order lies from 0, so there is always room above and below.
    private const int MostOrder = 1000;

    private readonly DecalTable _decals;
    private readonly GraphicsScenes _scenes;
    private readonly VolumeShapes _shapes;

    public DecalKind(DecalTable decals, GraphicsScenes scenes, VolumeShapes shapes)
        : base(Key, 49)
    {
        _decals = decals;
        _scenes = scenes;
        _shapes = shapes;
        SetRange("opacity", 0, 1);
        SetRange("order", -MostOrder, MostOrder);
        SetWhole("order");
        SetWhole("layer");
        SetRange("tiling", 0.01, 1000);
        SetFiles("material", new string[] { ".slmat" });
        SetDefaults("{ \"material\": \"\", \"opacity\": 1, \"order\": 0, \"tiling\": [1, 1] }");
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
        Span<float> tiling = stackalloc float[2];
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);

            int layer;
            if (!GraphicsScenes.TryReadLayer(fields, context, i, out layer))
            {
                continue;
            }

            Entity entity = entities[i];
            VolumeShape shape;
            if (!_shapes.TryGet(entity, out shape))
            {
                context.Problem(i, "its decal has no volume to fill: give the entity a volume.");
                continue;
            }

            Material? material = _scenes.ReadMaterial(fields, context, i);
            DecalDescription decal = new DecalDescription(material, shape.Size);
            decal.Opacity = fields.Number("opacity"u8, decal.Opacity);
            decal.Order = fields.Int("order"u8, decal.Order);
            if (fields.Numbers("tiling"u8, tiling))
            {
                decal.Tiling = new Vector2(tiling[0], tiling[1]);
            }

            _decals.Add(entity, in decal);
            _decals.SetLayer(entity, layer);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        DecalDescription decal = _decals.Get(entity);
        writer.WriteStartObject();
        if (decal.Material is not null)
        {
            writer.WriteString("material", decal.Material.Name);
        }

        writer.WriteNumber("opacity", decal.Opacity);
        writer.WriteNumber("order", decal.Order);
        writer.WriteStartArray("tiling");
        writer.WriteNumberValue(decal.Tiling.X);
        writer.WriteNumberValue(decal.Tiling.Y);
        writer.WriteEndArray();
        GraphicsScenes.WriteLayer(writer, _decals.GetLayer(entity));
        writer.WriteEndObject();
    }

    // A decal another table owns, such as a screen's, is written by that table's kind.
    public override bool Has(Entity entity)
    {
        return _decals.Has(entity) && !_decals.IsOwned(entity);
    }

    public override void Remove(Entity entity)
    {
        _decals.Remove(entity);
    }

    // The Render Manager forgets destroyed entities in all its tables at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_decals.Has(entity) || !_decals.WasChanged(entity))
            {
                continue;
            }

            DecalDescription decal = _decals.Get(entity);
            writer.Write(names.GetId(entity));
            writer.Write(decal.Opacity);
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            float opacity = reader.ReadNumber();
            Entity entity = names.Find(id);
            if (!entity.IsNone && _decals.Has(entity))
            {
                _decals.SetOpacity(entity, opacity);
            }
        }
    }
}
