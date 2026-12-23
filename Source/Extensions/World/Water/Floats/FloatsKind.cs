using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Water.Floats;

/// <summary>A body that floats, in scene files: <c>"floats": { "buoyancy": 1.4, "linearDrag": 0.5, "angularDrag": 0.05, "wake": 1, "extent": [0, 0, 0] }</c>, the extent zero for the body's own box.</summary>
internal sealed class FloatsKind : ComponentKind
{
    public const string Key = "floats";

    private readonly FloatTable _floats;
    private readonly PhysicsManager _physics;

    // Read after the bodies.
    public FloatsKind(FloatTable floats, PhysicsManager physics)
        : base(Key, 21)
    {
        BelongsToWorld = true;
        SetRange("buoyancy", 0.2, 10);
        SetRange("linearDrag", 0, 5);
        SetRange("angularDrag", 0, 5);
        SetRange("wake", 0, 2);
        SetDefaults("{ \"buoyancy\": 1.4, \"linearDrag\": 0.5, \"angularDrag\": 0.05, \"wake\": 1, \"extent\": [0, 0, 0] }");
        _floats = floats;
        _physics = physics;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        FloatDescription defaults = FloatDescription.Default();
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            FloatDescription description = defaults;
            description.Buoyancy = fields.Number("buoyancy"u8, defaults.Buoyancy, 0.2f, 10);
            description.LinearDrag = fields.Number("linearDrag"u8, defaults.LinearDrag, 0, 5);
            description.AngularDrag = fields.Number("angularDrag"u8, defaults.AngularDrag, 0, 5);
            description.Wake = fields.Number("wake"u8, defaults.Wake, 0, 2);
            Vector3 extent = fields.Vector("extent"u8, Vector3.Zero);
            description.Extent = Vector3.Max(extent, Vector3.Zero);
            if (!_physics.HasBody(entities[i]) || _physics.GetKind(entities[i]) != BodyKindType.Dynamic)
            {
                fields.TellWhole("needs a dynamic rigidBody beside it: what has none does not float.");
            }

            _floats.Add(entities[i], in description);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        FloatDescription description = _floats.GetDescription(entity);
        writer.WriteStartObject();
        writer.WriteNumber("buoyancy", description.Buoyancy);
        writer.WriteNumber("linearDrag", description.LinearDrag);
        writer.WriteNumber("angularDrag", description.AngularDrag);
        writer.WriteNumber("wake", description.Wake);
        writer.WriteStartArray("extent");
        writer.WriteNumberValue(description.Extent.X);
        writer.WriteNumberValue(description.Extent.Y);
        writer.WriteNumberValue(description.Extent.Z);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _floats.Has(entity) && !_floats.IsOwned(entity);
    }

    public override void Remove(Entity entity)
    {
        _floats.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _floats.RemoveDestroyed(destroyed);
    }
}
