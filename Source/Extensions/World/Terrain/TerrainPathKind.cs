using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Straylight.Framework;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Terrain;

/// <summary>
/// A road, a dyke or a ditch drawn over the ground in scene files: <c>"terrainPath": { "points": [[0, 1, 0], [22, 1.4, 4], [41, 2, 18]],
/// "width": 5, "bank": 3, "mode": "set", "layer": "Road" }</c>, or <c>"widths"</c>, one a point. It runs in a curve through the points,
/// in its entity's space, and is flat across.
/// </summary>
internal sealed class TerrainPathKind : TerrainShapeKind
{
    public const string Key = "terrainPath";

    private const float LeastWidth = 0.2f;
    private const float MostWidth = 200;

    // Metres between the places of the curve that are laid, while a path is not longer than so many of them.
    private const float Step = 1;

    private readonly Vector3[] _places = new Vector3[TerrainModifiers.MostPathPoints];
    private readonly float[] _halfWidths = new float[TerrainModifiers.MostPathPoints];

    public TerrainPathKind(Game game, TerrainTable table, TerrainModifiers modifiers)
        : base(Key, game, table, modifiers)
    {
        Exclude(TerrainAreaKind.Key);
        SetRange("width", LeastWidth, MostWidth);
        SetRange("widths", LeastWidth, MostWidth);
        SetDefaults("{ \"points\": [], \"width\": 4, \"widths\": [], \"bank\": 2, \"mode\": \"set\", \"layer\": \"\" }");
        SetStart("{ \"points\": [[0, 0, 0], [8, 0, 0]] }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            float[]? numbers = fields.Lists("points"u8, 3, 2, TerrainModifiers.MostPathPoints);
            if (numbers is null)
            {
                continue;
            }

            TerrainShape shape = default;
            shape.Points = MemoryMarshal.Cast<float, Vector3>(numbers.AsSpan()).ToArray();
            shape.Width = fields.Number("width"u8, 4);
            shape.Widths = ReadWidths(fields, shape.Points.Length);
            ReadCommon(fields, ref shape);
            Shapes.Add(entities[i]) = shape;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref readonly TerrainShape shape = ref Shapes.Get(entity);
        writer.WriteStartObject();
        ReadOnlySpan<Vector3> points = shape.Points;
        ReadOnlySpan<float> numbers = MemoryMarshal.Cast<Vector3, float>(points);
        FieldWriter.Lists(writer, "points"u8, numbers, 3);
        writer.WriteNumber("width", shape.Width);
        if (shape.Widths.Length > 0)
        {
            writer.WriteStartArray("widths");
            for (int i = 0; i < shape.Widths.Length; i++)
            {
                writer.WriteNumberValue(shape.Widths[i]);
            }

            writer.WriteEndArray();
        }

        WriteCommon(writer, in shape);
        writer.WriteEndObject();
    }

    protected override void Lay(Entity entity, in TerrainShape shape)
    {
        Rail rail = new Rail(shape.Points, false);
        int pieces = Math.Clamp((int)MathF.Ceiling(rail.Length / Step), 1, _places.Length - 1);
        int point = 0;
        for (int i = 0; i <= pieces; i++)
        {
            float along = rail.Length * i / pieces;
            float share = rail.GetShare(along, ref point);
            Vector3 place = rail.GetPoint(along);
            _places[i] = Vector3.Transform(place, shape.Place);
            float before = GetWidth(in shape, point);
            float after = GetWidth(in shape, point + 1);
            _halfWidths[i] = (before + ((after - before) * share)) / 2;
        }

        ReadOnlySpan<Vector3> places = _places.AsSpan(0, pieces + 1);
        ReadOnlySpan<float> halfWidths = _halfWidths.AsSpan(0, pieces + 1);
        Modifiers.SetPath(entity, places, halfWidths, shape.Bank, shape.Mode);
        Modifiers.SetLayer(entity, shape.Layer);
    }

    private static float[] ReadWidths(FieldReader fields, int points)
    {
        JsonElement list;
        if (!fields.TryGetList("widths"u8, out list) || list.GetArrayLength() == 0)
        {
            return Array.Empty<float>();
        }

        float[] widths = new float[points];
        if (!fields.Numbers("widths"u8, widths))
        {
            return Array.Empty<float>();
        }

        return widths;
    }

    private static float GetWidth(in TerrainShape shape, int point)
    {
        if (shape.Widths.Length == 0)
        {
            return shape.Width;
        }

        return shape.Widths[point];
    }
}
