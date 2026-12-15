using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Physics;

/// <summary>
/// Areas in scene files: <c>"trigger": { "shape": { "box": [2, 1, 2] }, "kind": "Area.BellYard", "activatedBy": "Role.Keeper" }</c>,
/// the kind a declared tag and <c>activatedBy</c> one too or left out. Not saved: after a save is laid back the areas tell again
/// who is in them.
/// </summary>
internal sealed class TriggerKind : ComponentKind
{
    public const string Key = "trigger";

    private readonly PhysicsManager _physics;
    private readonly PhysicsScenes _scenes;
    private readonly TagRegistry _tags;

    public TriggerKind(PhysicsManager physics, PhysicsScenes scenes, TagRegistry tags)
        : base(Key, 11)
    {
        _physics = physics;
        _scenes = scenes;
        _tags = tags;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its trigger is not an object.");
                continue;
            }

            if (!_scenes.TryReadShape(row, context, i, out ShapeHandle shape))
            {
                continue;
            }

            if (!TryReadTag(row, "kind"u8, context.Tags, out Tag kind) || kind.IsNone)
            {
                context.Problem(i, "its trigger's kind is not a declared tag.");
                continue;
            }

            if (!TryReadTag(row, "activatedBy"u8, context.Tags, out Tag activatedBy))
            {
                context.Problem(i, "its trigger's activatedBy is not a declared tag.");
                continue;
            }

            _physics.Triggers.Add(entities[i], shape, kind, activatedBy);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        TriggerTable triggers = _physics.Triggers;
        writer.WriteStartObject();
        _scenes.WriteShape(writer, triggers.GetShape(entity));
        writer.WriteString("kind", _tags.GetName(triggers.GetKind(entity)));
        Tag activatedBy = triggers.GetActivatedBy(entity);
        if (!activatedBy.IsNone)
        {
            writer.WriteString("activatedBy", _tags.GetName(activatedBy));
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _physics.Triggers.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _physics.Triggers.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _physics.Triggers.RemoveDestroyed(destroyed);
    }

    // None when the property is left out; false when it names no declared tag.
    private static bool TryReadTag(JsonElement row, ReadOnlySpan<byte> property, TagRegistry tags, out Tag tag)
    {
        tag = Tag.None;
        JsonElement value;
        if (!row.TryGetProperty(property, out value))
        {
            return true;
        }

        string? name = value.GetString();
        return name is not null && tags.TryGet(name, out tag);
    }
}
