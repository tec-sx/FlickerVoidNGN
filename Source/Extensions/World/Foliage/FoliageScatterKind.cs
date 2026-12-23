using System;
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
/// <c>radius</c>, or an <c>outline</c> of corners, <c>"outline": [[0, 0], [30, 4], [12, 28]]</c>, across and down from the entity; the first plant is placed first. Its plants are in no file: they come out the same each time.
/// </summary>
internal sealed class FoliageScatterKind : ComponentKind
{
    public const string Key = "foliageScatter";
    private const int MostRules = 32;
    private const int MostCorners = 64;
    private static readonly string[] Shapes = new string[] { "box", "disc", "outline" };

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
        Exclude(FoliageFieldKind.Key);
        _table = table;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        Span<float> size = stackalloc float[2];
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            PlantRule[] rules = PlantRule.ReadList(fields, "plants"u8, MostRules, context, i);
            ref FoliageSource source = ref _table.Sources.Add(entities[i]);
            source = default;
            source.Rules = rules;
            int shape = fields.Word("shape"u8, Shapes, 0);
            source.IsDisc = shape == 1;
            if (shape == 2)
            {
                source.Outline = ReadOutline(fields, context, i);
            }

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
        if (source.Outline is not null)
        {
            WriteOutline(writer, source.Outline);
        }
        else if (source.IsDisc)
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
        PlantRule.WriteList(writer, "plants", source.Rules);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        int row;
        return _table.Sources.TryGetRow(entity, out row) && !_table.Sources.Rows[row].IsSingle && _table.Sources.Rows[row].Field is null;
    }

    public override void Remove(Entity entity)
    {
        _table.RemoveSource(entity);
    }

    // The foliage kind forgets destroyed entities for all three.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    // An area of fewer than three corners holds nothing.
    private static Vector2[] ReadOutline(FieldReader fields, SceneContext context, int row)
    {
        JsonElement list;
        if (!fields.TryGetList("outline"u8, out list) || list.GetArrayLength() < 3)
        {
            context.Problem(row, "its outline has fewer than three corners, so nothing grows in it.");
            return new Vector2[1];
        }

        Vector2[] outline = new Vector2[Math.Min(list.GetArrayLength(), MostCorners)];
        for (int i = 0; i < outline.Length; i++)
        {
            JsonElement corner = list[i];
            if (corner.ValueKind != JsonValueKind.Array || corner.GetArrayLength() != 2 || corner[0].ValueKind != JsonValueKind.Number || corner[1].ValueKind != JsonValueKind.Number)
            {
                context.Problem(row, "a corner of its outline is not two numbers, so nothing grows in it.");
                return new Vector2[1];
            }

            outline[i] = new Vector2(corner[0].GetSingle(), corner[1].GetSingle());
        }

        return outline;
    }

    private static void WriteOutline(Utf8JsonWriter writer, Vector2[] outline)
    {
        writer.WriteString("shape", "outline");
        writer.WriteStartArray("outline");
        for (int i = 0; i < outline.Length; i++)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(outline[i].X);
            writer.WriteNumberValue(outline[i].Y);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }
}
