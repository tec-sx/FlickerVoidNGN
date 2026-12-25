using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Straylight.Extensions.Water.Looks;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Water;

/// <summary>
/// A body of water in scene files, its look a <c>.slwater</c>. A river: <c>"water": { "shape": "river", "look":
/// "Extensions/Water/Looks/MountainRiver.slwater", "points": [[12, 31, 4, 5, 0.8, 1.2], [30, 30.4, 9, 6, 0.9, 1]], "carve": true,
/// "bank": 1.5, "sound": true }</c>, each point the middle of its surface in the entity's space, then how wide, how deep and how fast
/// it is there. A lake at the entity's height: <c>{ "shape": "lake", "outline": [[-30, -18], [33, -9], [-6, 24]], "depth": 2, "carve":
/// false, "bank": 1.5, "heading": 40 }</c>. The sea: <c>{ "shape": "sea", "heading": 250, "shore": 1024 }</c>.
/// </summary>
internal sealed class WaterKind : ComponentKind
{
    public const string Key = "water";

    private const int PointNumbers = 6;

    private static readonly string[] Shapes = new string[] { "river", "lake", "sea" };

    private readonly WaterTable _waters;

    public WaterKind(WaterTable waters)
        : base(Key, 4)
    {
        BelongsToWorld = true;
        ReadsOver = true;
        SetChoices("shape", Shapes);
        SetFiles("look", new string[] { WaterLook.Extension });
        SetRange("bank", 0, 20);
        SetRange("depth", 0.1, 60);
        SetRange("heading", 0, 360);
        SetRange("shore", 64, 4096);
        SetDefaults("{ \"shape\": \"river\", \"look\": \"" + WaterShape.DefaultLook + "\", \"points\": [], \"outline\": [], \"depth\": 2, \"carve\": false, \"bank\": 1.5, \"heading\": 0, \"shore\": 1024, \"sound\": true }");
        SetStart("{ \"shape\": \"river\", \"points\": [[0, 0, 0, 4, 0.8, 1], [0, 0, -12, 4, 0.8, 1]], \"carve\": true }");
        _waters = waters;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            WaterShape? shape = ReadShape(fields);
            if (shape is null)
            {
                _waters.Remove(entities[i]);
            }
            else if (!_waters.Add(entities[i], shape))
            {
                fields.TellWhole("is left out: a scene has " + WaterTable.Capacity.ToString(CultureInfo.InvariantCulture) + " bodies of water at most, and one sea.");
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        int row;
        _waters.TryGetRow(entity, out row);
        WaterShape shape = _waters.GetShape(row);
        writer.WriteStartObject();
        writer.WriteString("shape", Shapes[(int)shape.Type]);
        writer.WriteString("look", shape.Look);
        if (shape.Type == WaterShapeType.River)
        {
            ReadOnlySpan<RiverPoint> points = shape.Points;
            ReadOnlySpan<float> numbers = MemoryMarshal.Cast<RiverPoint, float>(points);
            FieldWriter.Lists(writer, "points"u8, numbers, PointNumbers);
        }
        else
        {
            writer.WriteNumber("heading", shape.Heading);
        }

        if (shape.Type == WaterShapeType.Lake)
        {
            ReadOnlySpan<Vector2> outline = shape.Outline;
            ReadOnlySpan<float> numbers = MemoryMarshal.Cast<Vector2, float>(outline);
            FieldWriter.Lists(writer, "outline"u8, numbers, 2);
            writer.WriteNumber("depth", shape.Depth);
        }

        if (shape.Type == WaterShapeType.Sea)
        {
            writer.WriteNumber("shore", shape.Shore);
        }
        else
        {
            writer.WriteBoolean("carve", shape.Carves);
            writer.WriteNumber("bank", shape.Bank);
        }

        writer.WriteBoolean("sound", shape.Sounds);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _waters.TryGetRow(entity, out _);
    }

    public override void Remove(Entity entity)
    {
        _waters.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length && _waters.Count > 0; i++)
        {
            _waters.Remove(destroyed[i]);
        }
    }

    private static WaterShape? ReadShape(FieldReader fields)
    {
        WaterShape shape = new WaterShape();
        shape.Type = (WaterShapeType)fields.Word("shape"u8, Shapes, (int)WaterShapeType.River);
        shape.Look = fields.Text("look"u8, WaterShape.DefaultLook);
        shape.Sounds = fields.Switch("sound"u8, true);
        if (shape.Type == WaterShapeType.River)
        {
            float[]? numbers = fields.Lists("points"u8, PointNumbers, WaterShape.LeastPoints, WaterShape.MostPoints);
            if (numbers is null)
            {
                return null;
            }

            shape.Points = MakePoints(numbers, fields);
        }
        else
        {
            shape.Heading = fields.Number("heading"u8, 0);
        }

        if (shape.Type == WaterShapeType.Lake)
        {
            float[]? numbers = fields.Lists("outline"u8, 2, WaterShape.LeastCorners, WaterShape.MostPoints);
            if (numbers is null)
            {
                return null;
            }

            shape.Outline = MemoryMarshal.Cast<float, Vector2>(numbers.AsSpan()).ToArray();
            shape.Depth = fields.Number("depth"u8, 2);
        }

        if (shape.Type == WaterShapeType.Sea)
        {
            shape.Shore = fields.Number("shore"u8, 1024);
            return shape;
        }

        shape.Carves = fields.Switch("carve"u8, shape.Type == WaterShapeType.River);
        shape.Bank = fields.Number("bank"u8, 1.5f);
        return shape;
    }

    private static RiverPoint[] MakePoints(float[] numbers, FieldReader fields)
    {
        RiverPoint[] points = new RiverPoint[numbers.Length / PointNumbers];
        for (int i = 0; i < points.Length; i++)
        {
            ReadOnlySpan<float> read = numbers.AsSpan(i * PointNumbers, PointNumbers);
            RiverPoint point = new RiverPoint();
            point.Position = new Vector3(read[0], read[1], read[2]);
            point.Width = Math.Clamp(read[3], 0.5f, 200);
            point.Depth = Math.Clamp(read[4], 0.05f, 30);
            point.Speed = Math.Clamp(read[5], 0, 12);
            points[i] = point;
            string which = i.ToString(CultureInfo.InvariantCulture);
            if (point.Width != read[3] || point.Depth != read[4] || point.Speed != read[5])
            {
                fields.Tell("points"u8, "has a point " + which + " outside a width of 0.5 to 200, a depth of 0.05 to 30 and a speed of 0 to 12, so the nearest is used.");
            }

            if (i > 0 && point.Position.Y > points[i - 1].Position.Y + 0.05f)
            {
                fields.Tell("points"u8, "climbs at point " + which + "; water runs down, so it stays level there.");
            }
        }

        return points;
    }
}
