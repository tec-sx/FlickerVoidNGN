using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Navigation.Perception;

/// <summary>
/// What perceivers may see, in scene files: <c>"perceivable": { "height": 1.6, "kind": "Perceivable.Person" }</c>, the height of
/// its middle over its place and its kind a declared tag; the height may be left out. Not saved: it never changes while playing.
/// </summary>
internal sealed class PerceivableKind : ComponentKind
{
    public const string Key = "perceivable";

    private readonly PerceptionTable _perception;
    private readonly TagRegistry _tags;

    public PerceivableKind(PerceptionTable perception, TagRegistry tags)
        : base(Key, 20)
    {
        BelongsToWorld = true;
        _perception = perception;
        _tags = tags;
        SetTag("kind");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            Tag kind = fields.KnownTag("kind"u8, context.Tags);
            float height = fields.Number("height"u8, 1);
            _perception.AddPerceivable(entities[i], height, kind);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteNumber("height", _perception.GetHeight(entity));
        Tag kind = _perception.GetKind(entity);
        if (!kind.IsNone)
        {
            writer.WriteString("kind", _tags.GetName(kind));
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _perception.IsPerceivable(entity);
    }

    public override void Remove(Entity entity)
    {
        _perception.RemovePerceivable(entity);
    }

    // The Navigation Manager forgets destroyed entities in all its parts at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }
}
