using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics.Layers;
using Straylight.Framework.Gameplay.Physics.Shapes;
using Straylight.Framework.Reading;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Physics.Bodies;

/// <summary>
/// Bodies in scene files: <c>"rigidBody": { "kind": "dynamic", "shape": { "box": [0.4, 0.4, 0.4] }, "mass": 20, "friction":
/// 0.5, "restitution": 0, "layer": "moving", "obstacle": false }</c>; all but the shape may be left out (a static body on the
/// Static layer, an obstacle). Read after the transforms, so a body starts at its entity's place. Saves keep the velocities of
/// the bodies that move, and a save laid back puts every body at its transform's place.
/// </summary>
internal sealed class RigidBodyKind : ComponentKind
{
    public const string Key = "rigidBody";

    private static readonly string[] KindNames = { "static", "kinematic", "dynamic" };
    private static readonly string[] LayerNames = { "static", "moving", "character", "debris" };

    private readonly PhysicsManager _physics;
    private readonly PhysicsScenes _scenes;

    public RigidBodyKind(PhysicsManager physics, PhysicsScenes scenes)
        : base(Key, 10)
    {
        Exclude("solid");
        BelongsToWorld = true;
        SetChoices("kind", KindNames);
        SetChoices("layer", LayerNames);
        SetRange("mass", 0, PhysicsManager.MostMass);
        SetRange("friction", 0, PhysicsManager.MostMass);
        SetRange("restitution", 0, 1);
        _physics = physics;
        _scenes = scenes;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            FieldReader fields = FieldReader.ForRow(row, this, context, i);

            BodyKindType kind = BodyKindType.Static;
            int kindIndex;
            if (!TryReadName(row, "kind"u8, KindNames, out kindIndex))
            {
                context.Problem(i, "its body's kind is not static, kinematic or dynamic.");
                continue;
            }

            if (kindIndex >= 0)
            {
                kind = (BodyKindType)kindIndex;
            }

            ShapeHandle shape;
            if (!_scenes.TryReadShape(row, context, i, out shape))
            {
                continue;
            }

            BodyDescription description = BodyDescription.Of(kind, shape);
            description.Mass = fields.Number("mass"u8, 0);
            description.Friction = fields.Number("friction"u8, description.Friction);
            description.Restitution = fields.Number("restitution"u8, 0);
            int layer;
            if (!TryReadName(row, "layer"u8, LayerNames, out layer))
            {
                context.Problem(i, "its body's layer is not static, moving, character or debris.");
                continue;
            }

            if (layer >= 0)
            {
                description.Layer = (PhysicsLayerType)layer;
            }

            description.IsObstacle = fields.Switch("obstacle"u8, description.IsObstacle);
            try
            {
                _physics.AddBody(entities[i], description);
            }
            catch (ArgumentException exception)
            {
                context.Problem(i, exception.Message);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        BodyDescription description = _physics.GetDescription(entity);
        writer.WriteStartObject();
        writer.WriteString("kind", KindNames[(int)description.Kind]);
        _scenes.WriteShape(writer, description.Shape);
        if (description.Mass > 0)
        {
            writer.WriteNumber("mass", description.Mass);
        }

        writer.WriteNumber("friction", description.Friction);
        writer.WriteNumber("restitution", description.Restitution);
        writer.WriteString("layer", LayerNames[(int)description.Layer]);
        writer.WriteBoolean("obstacle", description.IsObstacle);
        writer.WriteEndObject();
    }

    // A body another table owns, such as a solid's, is written by that table's kind.
    public override bool Has(Entity entity)
    {
        return _physics.HasBody(entity) && !_physics.IsOwned(entity);
    }

    public override void Remove(Entity entity)
    {
        _physics.RemoveBody(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _physics.RemoveDestroyed(destroyed);
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_physics.HasBody(entity) || _physics.GetKind(entity) == BodyKindType.Static)
            {
                continue;
            }

            Vector3 velocity = _physics.GetVelocity(entity);
            Vector3 turning = _physics.GetAngularVelocity(entity);
            if (velocity == Vector3.Zero && turning == Vector3.Zero)
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write(velocity.X);
            writer.Write(velocity.Y);
            writer.Write(velocity.Z);
            writer.Write(turning.X);
            writer.Write(turning.Y);
            writer.Write(turning.Z);
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_physics.HasBody(entity))
            {
                continue;
            }

            _physics.PlaceAtTransform(entity);
            if (_physics.GetKind(entity) != BodyKindType.Static)
            {
                _physics.SetVelocity(entity, Vector3.Zero);
                _physics.SetAngularVelocity(entity, Vector3.Zero);
            }
        }

        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            float x = reader.ReadNumber();
            float y = reader.ReadNumber();
            float z = reader.ReadNumber();
            float tx = reader.ReadNumber();
            float ty = reader.ReadNumber();
            float tz = reader.ReadNumber();
            Entity entity = names.Find(id);
            if (entity.IsNone || !_physics.HasBody(entity) || _physics.GetKind(entity) == BodyKindType.Static)
            {
                continue;
            }

            _physics.SetVelocity(entity, new Vector3(x, y, z));
            _physics.SetAngularVelocity(entity, new Vector3(tx, ty, tz));
        }
    }

    // -1 when the name is not written; false when it is written and is none of the names.
    private static bool TryReadName(JsonElement row, ReadOnlySpan<byte> property, string[] names, out int index)
    {
        index = -1;
        JsonElement value;
        if (!row.TryGetProperty(property, out value))
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        for (int i = 0; i < names.Length; i++)
        {
            if (value.ValueEquals(names[i]))
            {
                index = i;
                return true;
            }
        }

        return false;
    }
}
