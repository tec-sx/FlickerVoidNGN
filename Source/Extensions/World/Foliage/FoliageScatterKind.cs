using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Foliage;

/// <summary>
/// An area round its entity filled with plants by rule, in scene files: <c>"foliageScatter": { "shape": "box", "size": [40, 30], "height": 20,
/// "seed": 9, "plants": [ { "plant": "Foliage/Oak.slfoliage", "spacing": 9, "density": 0.6, "keepsClear": 2.5, "slope": [0, 30], "layer":
/// "Forest", "layerLeast": 0.4, "altitude": [0, 80], "noise": [24, 0.7], "scale": [0.8, 1.2] } ] }</c>, or a <c>disc</c> of a
/// <c>radius</c>; the first plant is placed first. Its plants are in no file: they come out the same each time.
/// </summary>
internal sealed class FoliageScatterKind : ComponentKind
{
    public const string Key = "foliageScatter";
    private const int MostRules = 32;
    private static readonly string[] Shapes = new string[] { "box", "disc" };

    private readonly FoliageTable _table;

    public FoliageScatterKind(FoliageTable table)
        : base(Key, 61)
    {
        BelongsToWorld = true;
        SetChoices("shape", Shapes);
        SetRange("size", 0.5, 2000);
        SetRange("radius", 0.25, 1000);
        SetRange("height", 1, 500);
        SetRange("seed", 0, int.MaxValue);
        _table = table;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        List<PlantRule> rules = new List<PlantRule>();
        Span<float> size = stackalloc float[2];
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            rules.Clear();
            JsonElement list;
            if (fields.TryGetList("plants"u8, out list))
            {
                foreach (JsonElement element in list.EnumerateArray())
                {
                    string where = "plant " + rules.Count.ToString(CultureInfo.InvariantCulture);
                    FieldReader entry = fields.Over(element, where);
                    PlantRule rule = PlantRule.Read(entry);
                    if (rule.Plant.Length == 0)
                    {
                        context.Problem(i, "an entry of its foliageScatter names no plant.");
                        continue;
                    }

                    if (rules.Count == MostRules)
                    {
                        context.Problem(i, "its foliageScatter has more than 32 plants, so the rest are left out.");
                        break;
                    }

                    rules.Add(rule);
                }
            }

            ref FoliageSource source = ref _table.Sources.Add(entities[i]);
            source = default;
            source.Rules = rules.ToArray();
            source.IsDisc = fields.Word("shape"u8, Shapes, 0) == 1;
            size[0] = 20;
            size[1] = 20;
            fields.Numbers("size"u8, size);
            source.Size = new Vector2(size[0], size[1]);
            source.Radius = fields.Number("radius"u8, 10);
            source.Height = fields.Number("height"u8, 20);
            source.Seed = fields.Int("seed"u8, 0);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref FoliageSource source = ref _table.Sources.Get(entity);
        writer.WriteStartObject();
        if (source.IsDisc)
        {
            writer.WriteString("shape", "disc");
            writer.WriteNumber("radius", source.Radius);
        }
        else
        {
            writer.WriteString("shape", "box");
            writer.WriteStartArray("size");
            writer.WriteNumberValue(source.Size.X);
            writer.WriteNumberValue(source.Size.Y);
            writer.WriteEndArray();
        }

        writer.WriteNumber("height", source.Height);
        writer.WriteNumber("seed", source.Seed);
        writer.WriteStartArray("plants");
        for (int i = 0; i < source.Rules.Length; i++)
        {
            source.Rules[i].Write(writer);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        int row;
        return _table.Sources.TryGetRow(entity, out row) && !_table.Sources.Rows[row].IsSingle;
    }

    public override void Remove(Entity entity)
    {
        _table.RemoveSource(entity);
    }

    // The foliage kind forgets destroyed entities for both.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }
}
