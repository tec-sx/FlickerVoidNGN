using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Boids;

/// <summary>
/// A flock in scene files: <c>"flock": { "count": 40, "size": [16, 6, 16], "speed": 4, "sight": 2, "spacing": 0.8 }</c> on an entity with
/// an <c>instanceBatch</c>, whose copies it makes and flies about the entity, however many the batch has in its file. Not saved.
/// </summary>
internal sealed class FlockKind : ComponentKind
{
    public const string Key = "flock";

    private readonly FlockTable _flocks;

    public FlockKind(FlockTable flocks)
        : base(Key, 47)
    {
        _flocks = flocks;
        SetRange("count", 1, FlockDescription.MostBoids);
        SetWhole("count");
        SetRange("size", 1, 1000);
        SetRange("speed", 0.1, 100);
        SetRange("sight", 0.1, 100);
        SetRange("spacing", 0.01, 100);
        SetDefaults("{ \"count\": 40, \"size\": [16, 6, 16], \"speed\": 4, \"sight\": 2, \"spacing\": 0.8 }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            FlockDescription description = FlockDescription.Default;
            description.Count = fields.Int("count"u8, description.Count);
            description.Size = fields.Vector("size"u8, description.Size);
            description.Speed = fields.Number("speed"u8, description.Speed);
            description.Sight = fields.Number("sight"u8, description.Sight);
            description.Spacing = fields.Number("spacing"u8, description.Spacing);
            _flocks.Add(entities[i], in description);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref readonly FlockDescription description = ref _flocks.Get(entity);
        writer.WriteStartObject();
        writer.WriteNumber("count", description.Count);
        FieldWriter.Vector(writer, "size"u8, description.Size);
        writer.WriteNumber("speed", description.Speed);
        writer.WriteNumber("sight", description.Sight);
        writer.WriteNumber("spacing", description.Spacing);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _flocks.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _flocks.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_flocks.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            _flocks.Remove(destroyed[i]);
        }
    }
}
