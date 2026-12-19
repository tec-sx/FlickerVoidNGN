using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Scenes;

/// <summary>
/// Volumes in scene files: <c>"volume": { "shape": "box", "size": [4, 3, 4] }</c> (shape <c>box</c> or <c>ball</c>, the size whole and
/// centred on the entity). It means nothing alone: the entity's <c>fog</c>, <c>indoor</c>, <c>probes</c> and <c>trigger</c> rows take
/// its shape, so read before them. Not saved: nothing about a volume changes while playing.
/// </summary>
public sealed class VolumeShapeKind : ComponentKind
{
    public const string Key = "volume";

    /// <summary>The size of a volume whose row gives none.</summary>
    public static readonly Vector3 DefaultSize = new Vector3(4, 3, 4);

    private readonly VolumeShapes _shapes;

    public VolumeShapeKind(VolumeShapes shapes)
        : base(Key, 5)
    {
        _shapes = shapes;
        SetChoices("shape", new string[] { "box", "ball" });
        SetStart("{ \"shape\": \"box\", \"size\": [4, 3, 4] }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its volume is not an object.");
                continue;
            }

            VolumeShape shape = new VolumeShape(VolumeShapeType.Box, DefaultSize);
            JsonElement value;
            if (row.TryGetProperty("shape"u8, out value))
            {
                string? name = value.GetString();
                if (string.Equals(name, "ball", StringComparison.Ordinal))
                {
                    shape.Type = VolumeShapeType.Ball;
                }
                else if (!string.Equals(name, "box", StringComparison.Ordinal))
                {
                    context.Problem(i, "its volume's shape " + name + " is neither box nor ball; it is a box.");
                }
            }

            if (row.TryGetProperty("size"u8, out value))
            {
                Vector3 size;
                if (!TryReadSize(value, out size))
                {
                    context.Problem(i, "its volume's size is not three numbers above zero.");
                    continue;
                }

                shape.Size = size;
            }

            _shapes.Set(entities[i], in shape);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        VolumeShape shape;
        _shapes.TryGet(entity, out shape);
        writer.WriteStartObject();
        string name = "box";
        if (shape.Type == VolumeShapeType.Ball)
        {
            name = "ball";
        }

        writer.WriteString("shape", name);
        writer.WriteStartArray("size");
        writer.WriteNumberValue(shape.Size.X);
        writer.WriteNumberValue(shape.Size.Y);
        writer.WriteNumberValue(shape.Size.Z);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _shapes.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _shapes.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _shapes.RemoveDestroyed(destroyed);
    }

    private static bool TryReadSize(JsonElement value, out Vector3 size)
    {
        size = Vector3.Zero;
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
        {
            return false;
        }

        Span<float> numbers = stackalloc float[3];
        int at = 0;
        foreach (JsonElement item in value.EnumerateArray())
        {
            float number;
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetSingle(out number) || number <= 0)
            {
                return false;
            }

            numbers[at] = number;
            at++;
        }

        size = new Vector3(numbers[0], numbers[1], numbers[2]);
        return true;
    }
}
