using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Physics;

/// <summary>
/// What the physics kinds share while reading scenes: shapes written as <c>{ "box": [x, y, z] }</c> (half sizes),
/// <c>{ "sphere": r }</c> or <c>{ "capsule": [radius, height] }</c>, one shape for every entry of the same size.
/// </summary>
internal sealed class PhysicsScenes
{
    private readonly ShapeTable _shapes;
    private readonly Dictionary<Vector4, ShapeHandle> _shared = new Dictionary<Vector4, ShapeHandle>();

    public PhysicsScenes(ShapeTable shapes)
    {
        _shapes = shapes;
    }

    public bool TryReadShape(JsonElement data, SceneContext context, int row, out ShapeHandle shape)
    {
        shape = ShapeHandle.None;
        JsonElement shapeData;
        if (!data.TryGetProperty("shape"u8, out shapeData) || shapeData.ValueKind != JsonValueKind.Object)
        {
            context.Problem(row, "it has no shape.");
            return false;
        }

        Span<float> numbers = stackalloc float[3];
        JsonElement part;
        Vector4 key;
        if (shapeData.TryGetProperty("box"u8, out part) && ReadNumbers(part, numbers))
        {
            key = new Vector4(numbers[0], numbers[1], numbers[2], (float)ShapeKindType.Box);
        }
        else if (shapeData.TryGetProperty("sphere"u8, out part) && part.ValueKind == JsonValueKind.Number)
        {
            key = new Vector4(part.GetSingle(), 0, 0, (float)ShapeKindType.Sphere);
        }
        else if (shapeData.TryGetProperty("capsule"u8, out part) && ReadNumbers(part, numbers.Slice(0, 2)))
        {
            key = new Vector4(numbers[0], numbers[1], 0, (float)ShapeKindType.Capsule);
        }
        else
        {
            context.Problem(row, "its shape is not a box of three half sizes, a sphere's radius or a capsule's radius and height.");
            return false;
        }

        if (_shared.TryGetValue(key, out shape))
        {
            return true;
        }

        try
        {
            shape = Make(key);
        }
        catch (ArgumentException exception)
        {
            context.Problem(row, exception.Message);
            return false;
        }

        _shared.Add(key, shape);
        return true;
    }

    /// <summary>The shape of a volume: a box of its size, or a ball as wide as its size across X.</summary>
    public ShapeHandle GetVolumeShape(in VolumeShape volume)
    {
        Vector4 key;
        if (volume.Type == VolumeShapeType.Ball)
        {
            key = new Vector4(volume.Size.X / 2, 0, 0, (float)ShapeKindType.Sphere);
        }
        else
        {
            Vector3 half = volume.Size / 2;
            key = new Vector4(half.X, half.Y, half.Z, (float)ShapeKindType.Box);
        }

        ShapeHandle shape;
        if (_shared.TryGetValue(key, out shape))
        {
            return shape;
        }

        shape = Make(key);
        _shared.Add(key, shape);
        return shape;
    }

    public void WriteShape(Utf8JsonWriter writer, ShapeHandle shape)
    {
        ShapeKindType kind = _shapes.GetKind(shape);
        Vector3 size = _shapes.GetSize(shape);
        writer.WriteStartObject("shape");
        if (kind == ShapeKindType.Box)
        {
            WriteVector(writer, "box", size);
        }
        else if (kind == ShapeKindType.Sphere)
        {
            writer.WriteNumber("sphere", size.X);
        }
        else if (kind == ShapeKindType.Capsule)
        {
            writer.WriteStartArray("capsule");
            writer.WriteNumberValue(size.X);
            writer.WriteNumberValue(size.Y);
            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    public static bool ReadNumbers(JsonElement array, Span<float> numbers)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() != numbers.Length)
        {
            return false;
        }

        int i = 0;
        foreach (JsonElement number in array.EnumerateArray())
        {
            if (number.ValueKind != JsonValueKind.Number)
            {
                return false;
            }

            numbers[i] = number.GetSingle();
            i++;
        }

        return true;
    }

    public static float ReadNumber(JsonElement data, ReadOnlySpan<byte> name, float fallback)
    {
        JsonElement value;
        if (data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return fallback;
    }

    public static Vector3 ReadVector(JsonElement data, ReadOnlySpan<byte> name, Vector3 fallback)
    {
        JsonElement value;
        Span<float> numbers = stackalloc float[3];
        if (data.TryGetProperty(name, out value) && ReadNumbers(value, numbers))
        {
            return new Vector3(numbers[0], numbers[1], numbers[2]);
        }

        return fallback;
    }

    public static void WriteVector(Utf8JsonWriter writer, string name, Vector3 value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }

    private ShapeHandle Make(Vector4 key)
    {
        ShapeKindType kind = (ShapeKindType)(int)key.W;
        if (kind == ShapeKindType.Box)
        {
            return _shapes.AddBox(new Vector3(key.X, key.Y, key.Z));
        }

        if (kind == ShapeKindType.Sphere)
        {
            return _shapes.AddSphere(key.X);
        }

        return _shapes.AddCapsule(key.X, key.Y);
    }
}
