using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Foliage;

/// <summary>
/// One plant where its entity stands, in scene files: <c>"foliage": { "plant": "Foliage/Oak.slfoliage", "variant": 1, "scale": 1.1 }</c>,
/// turned with the entity about the vertical; without a variant its place picks one. A save keeps its felling, not its row.
/// </summary>
internal sealed class FoliageKind : ComponentKind
{
    public const string Key = "foliage";

    private readonly FoliageTable _table;

    public FoliageKind(FoliageTable table)
        : base(Key, 60)
    {
        BelongsToWorld = true;
        SetRange("variant", -1, 3);
        SetWhole("variant");
        SetRange("scale", 0.25, 4);
        Exclude(FoliageScatterKind.Key);
        Exclude(FoliageFieldKind.Key);
        _table = table;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            string plant = fields.Text("plant"u8, string.Empty);
            PlantRule rule = PlantRule.Of(plant);
            if (rule.Plant.Length == 0)
            {
                context.Problem(i, "its foliage names no plant.");
                continue;
            }

            ref FoliageSource source = ref _table.Sources.Add(entities[i]);
            source = default;
            source.IsSingle = true;
            source.Rules = new PlantRule[] { rule };
            source.Variant = fields.Int("variant"u8, -1);
            source.Scale = fields.Number("scale"u8, 1);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref FoliageSource source = ref _table.Sources.Get(entity);
        writer.WriteStartObject();
        writer.WriteString("plant", source.Rules[0].Plant);
        if (source.Variant >= 0)
        {
            writer.WriteNumber("variant", source.Variant);
        }

        writer.WriteNumber("scale", source.Scale);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        int row;
        return _table.Sources.TryGetRow(entity, out row) && _table.Sources.Rows[row].IsSingle;
    }

    public override void Remove(Entity entity)
    {
        _table.RemoveSource(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_table.Sources.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            _table.RemoveSource(destroyed[i]);
        }
    }
}
