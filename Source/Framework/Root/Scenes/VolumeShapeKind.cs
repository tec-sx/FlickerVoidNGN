using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;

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
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            VolumeShape shape = new VolumeShape(VolumeShapeType.Box, DefaultSize);
            string name = fields.Text("shape"u8, "box");
            if (string.Equals(name, "ball", StringComparison.Ordinal))
            {
                shape.Type = VolumeShapeType.Ball;
            }
            else if (!string.Equals(name, "box", StringComparison.Ordinal))
            {
                context.Problem(i, "its volume's shape " + name + " is neither box nor ball; it is a box.");
            }

            Vector3 size = fields.Vector("size"u8, DefaultSize);
            if (size.X > 0 && size.Y > 0 && size.Z > 0)
            {
                shape.Size = size;
            }
            else
            {
                fields.Tell("size"u8, "is not above zero, so its default is used.");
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
}
