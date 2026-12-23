using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Graphics.Touches;

/// <summary>What parts the grass and rings the water, in scene files: <c>"touches": { "radius": 0.3 }</c>, in metres. Not saved.</summary>
internal sealed class TouchKind : ComponentKind
{
    public const string Key = "touches";
    private const float DefaultRadius = 0.3f;

    private readonly TouchTable _touches;

    public TouchKind(TouchTable touches)
        : base(Key, 48)
    {
        _touches = touches;
        SetRange("radius", 0.05, 5);
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            float radius = fields.Number("radius"u8, DefaultRadius);
            _touches.Add(entities[i], radius);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteNumber("radius", _touches.GetRadius(entity));
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _touches.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _touches.Remove(entity);
    }

    // The Render Manager forgets destroyed entities in all its tables at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }
}
