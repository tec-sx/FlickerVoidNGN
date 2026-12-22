using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics.Shapes;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Physics.Triggers;

/// <summary>
/// Areas in scene files: <c>"trigger": { "kind": "Area.BellYard", "activatedBy": "Role.Keeper" }</c> on an entity with a
/// <c>volume</c>, whose shape it takes, or with its own <c>"shape": { "box": [2, 1, 2] }</c> (half sizes, a sphere or a capsule);
/// the kind a declared tag and <c>activatedBy</c> one too or left out. Not saved: after a save is laid back the areas tell again
/// who is in them.
/// </summary>
internal sealed class TriggerKind : ComponentKind
{
    public const string Key = "trigger";

    private readonly PhysicsManager _physics;
    private readonly PhysicsScenes _scenes;
    private readonly VolumeShapes _volumes;
    private readonly TagRegistry _tags;
    private readonly HashSet<Entity> _ofVolume = new HashSet<Entity>();

    public TriggerKind(PhysicsManager physics, PhysicsScenes scenes, VolumeShapes volumes, TagRegistry tags)
        : base(Key, 11)
    {
        BelongsToWorld = true;
        SetDefaults("{ \"kind\": \"\", \"activatedBy\": \"\" }");
        _physics = physics;
        _scenes = scenes;
        _volumes = volumes;
        _tags = tags;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            Entity entity = entities[i];
            ShapeHandle shape;
            VolumeShape volume;
            JsonElement own;
            bool ofVolume = false;
            if (!row.TryGetProperty("shape"u8, out own) && _volumes.TryGet(entity, out volume))
            {
                shape = _scenes.GetVolumeShape(in volume);
                ofVolume = true;
            }
            else if (!_scenes.TryReadShape(row, context, i, out shape))
            {
                continue;
            }

            Tag kind;
            if (!TryReadTag(row, "kind"u8, context.Tags, out kind) || kind.IsNone)
            {
                context.Problem(i, "its trigger's kind is not a declared tag.");
                continue;
            }

            Tag activatedBy;
            if (!TryReadTag(row, "activatedBy"u8, context.Tags, out activatedBy))
            {
                context.Problem(i, "its trigger's activatedBy is not a declared tag.");
                continue;
            }

            _physics.Triggers.Add(entity, shape, kind, activatedBy);
            if (ofVolume)
            {
                _ofVolume.Add(entity);
            }
            else
            {
                _ofVolume.Remove(entity);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        TriggerTable triggers = _physics.Triggers;
        writer.WriteStartObject();
        if (!_ofVolume.Contains(entity))
        {
            _scenes.WriteShape(writer, triggers.GetShape(entity));
        }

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
        _ofVolume.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _physics.Triggers.RemoveDestroyed(destroyed);
        if (_ofVolume.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            _ofVolume.Remove(destroyed[i]);
        }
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

        if (value.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        string name = value.GetString()!;
        return tags.TryGet(name, out tag);
    }
}
