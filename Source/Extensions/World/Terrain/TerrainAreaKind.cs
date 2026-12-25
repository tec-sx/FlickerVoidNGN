using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Terrain;

/// <summary>
/// A plateau, a pit or a hole drawn over the ground in scene files: <c>"terrainArea": { "outline": [[0, 0], [18, 0], [18, 12], [0, 12]],
/// "height": 2, "bank": 4, "mode": "set", "layer": "Yard" }</c> in its entity's space, or <c>"hole": true</c> for no ground there at all.
/// </summary>
internal sealed class TerrainAreaKind : TerrainShapeKind
{
    public const string Key = "terrainArea";

    private readonly Vector2[] _outline = new Vector2[TerrainModifiers.MostOutlinePoints];

    public TerrainAreaKind(Game game, TerrainTable table, TerrainModifiers modifiers)
        : base(Key, game, table, modifiers)
    {
        Exclude(TerrainPathKind.Key);
        SetRange("height", TerrainGrid.LowestHeight, TerrainGrid.HighestHeight);
        SetDefaults("{ \"outline\": [], \"height\": 0, \"bank\": 2, \"mode\": \"set\", \"layer\": \"\", \"hole\": false }");
        SetStart("{ \"outline\": [[-4, -4], [4, -4], [4, 4], [-4, 4]] }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            float[]? numbers = fields.Lists("outline"u8, 2, 3, TerrainModifiers.MostOutlinePoints);
            if (numbers is null)
            {
                continue;
            }

            Vector3[] outline = new Vector3[numbers.Length / 2];
            for (int point = 0; point < outline.Length; point++)
            {
                outline[point] = new Vector3(numbers[point * 2], 0, numbers[(point * 2) + 1]);
            }

            if (CrossesItself(outline))
            {
                fields.Tell("outline"u8, "crosses itself, so where it does the ground inside is taken for outside.");
            }

            TerrainShape shape = default;
            shape.Points = outline;
            shape.Height = fields.Number("height"u8, 0);
            shape.IsHole = fields.Switch("hole"u8, false);
            ReadCommon(fields, ref shape);
            Shapes.Add(entities[i]) = shape;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref readonly TerrainShape shape = ref Shapes.Get(entity);
        writer.WriteStartObject();
        writer.WriteStartArray("outline");
        for (int i = 0; i < shape.Points.Length; i++)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(shape.Points[i].X);
            writer.WriteNumberValue(shape.Points[i].Z);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        writer.WriteNumber("height", shape.Height);
        WriteCommon(writer, in shape);
        writer.WriteBoolean("hole", shape.IsHole);
        writer.WriteEndObject();
    }

    protected override void Lay(Entity entity, in TerrainShape shape)
    {
        for (int i = 0; i < shape.Points.Length; i++)
        {
            Vector3 place = Vector3.Transform(shape.Points[i], shape.Place);
            _outline[i] = new Vector2(place.X, place.Z);
        }

        ReadOnlySpan<Vector2> outline = _outline.AsSpan(0, shape.Points.Length);
        if (shape.IsHole)
        {
            Modifiers.SetHole(entity, outline);
            return;
        }

        Vector3 level = Vector3.Transform(new Vector3(0, shape.Height, 0), shape.Place);
        Modifiers.SetArea(entity, outline, level.Y, shape.Bank, shape.Mode);
        Modifiers.SetLayer(entity, shape.Layer);
    }

    private static bool CrossesItself(ReadOnlySpan<Vector3> outline)
    {
        for (int i = 0; i < outline.Length; i++)
        {
            Vector3 from = outline[i];
            Vector3 to = outline[(i + 1) % outline.Length];
            for (int j = i + 1; j < outline.Length; j++)
            {
                Vector3 otherFrom = outline[j];
                Vector3 otherTo = outline[(j + 1) % outline.Length];
                if (IsLeft(from, to, otherFrom) * IsLeft(from, to, otherTo) < 0 && IsLeft(otherFrom, otherTo, from) * IsLeft(otherFrom, otherTo, to) < 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Twice the area of the three places seen from above: above 0 on one side of the line, below on the other, 0 on it.
    private static float IsLeft(Vector3 from, Vector3 to, Vector3 place)
    {
        return ((to.X - from.X) * (place.Z - from.Z)) - ((place.X - from.X) * (to.Z - from.Z));
    }
}
