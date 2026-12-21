using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Physics;

/// <summary>
/// Joints in scene files, on an entity with a dynamic body: <c>"joint": { "type": "hinge", "parent": "&lt;id&gt;", "point":
/// [0, 0, 0.45], "axis": [0, 1, 0], "min": -100, "max": 100, "maxForce": 500, "target": 0, "speed": 90 }</c>, a hinge's angles in
/// degrees and a slider's in metres; with no parent it hangs on the world. Saves keep each joint's target and speed.
/// </summary>
internal sealed class JointKind : ComponentKind
{
    public const string Key = "joint";

    private const float Degrees = MathF.PI / 180;

    private readonly PhysicsManager _physics;
    private readonly EntityNames _names;
    private readonly ComponentTable<JointHandle> _joints = new ComponentTable<JointHandle>();

    public JointKind(PhysicsManager physics, EntityNames names)
        : base(Key, 12)
    {
        SetChoices("type", new string[] { "hinge", "slider" });
        SetEntity("parent");
        SetDefaults("{ \"type\": \"hinge\", \"parent\": \"\", \"point\": [0, 0, 0], \"axis\": [0, 1, 0], \"min\": 0, \"max\": 0, \"maxForce\": 0, \"target\": 0, \"speed\": 0 }");
        _physics = physics;
        _names = names;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public JointHandle Get(Entity entity)
    {
        int row;
        if (_joints.TryGetRow(entity, out row))
        {
            return _joints.Rows[row];
        }

        return JointHandle.None;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its joint is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(row, this, context, i);

            Entity entity = entities[i];
            if (!_physics.HasBody(entity) || _physics.GetKind(entity) != BodyKindType.Dynamic)
            {
                context.Problem(i, "a joint needs a dynamic body on its entity.");
                continue;
            }

            Entity parent = Entity.None;
            JsonElement parentData;
            string parentText = string.Empty;
            if (row.TryGetProperty("parent"u8, out parentData) && parentData.ValueKind == JsonValueKind.String)
            {
                parentText = parentData.GetString() ?? string.Empty;
            }

            if (parentText.Length > 0)
            {
                string text = parentText;
                EntityId id;
                if (EntityId.TryParse(text, out id))
                {
                    parent = context.Resolve(i, id);
                }

                if (parent.IsNone || !_physics.HasBody(parent))
                {
                    context.Problem(i, "its joint's parent is no entity with a body.");
                    continue;
                }
            }

            bool hinge = true;
            JsonElement type;
            if (row.TryGetProperty("type"u8, out type) && type.ValueEquals("slider"u8))
            {
                hinge = false;
            }

            float unit = 1;
            if (hinge)
            {
                unit = Degrees;
            }

            Vector3 axis = fields.Vector("axis"u8, Vector3.UnitY);
            float min = fields.Number("min"u8, 0) * unit;
            float max = fields.Number("max"u8, 0) * unit;
            float limit = fields.Number("maxForce"u8, 0);
            JointHandle joint;
            if (hinge)
            {
                HingeDescription description = new HingeDescription();
                description.Point = fields.Vector("point"u8, Vector3.Zero);
                description.Axis = axis;
                description.Min = min;
                description.Max = max;
                description.MaxTorque = limit;
                joint = _physics.Joints.AddHinge(entity, parent, description);
            }
            else
            {
                SliderDescription description = new SliderDescription();
                description.Axis = axis;
                description.Min = min;
                description.Max = max;
                description.MaxForce = limit;
                joint = _physics.Joints.AddSlider(entity, parent, description);
            }

            _joints.Add(entity) = joint;
            float target = fields.Number("target"u8, 0) * unit;
            float speed = fields.Number("speed"u8, 0) * unit;
            if (target != 0)
            {
                _physics.Joints.SetTarget(joint, target, speed);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        JointHandle joint = _joints.Get(entity);
        JointTable joints = _physics.Joints;
        joints.GetDescription(joint, out Vector3 point, out Vector3 axis, out float min, out float max, out float limit);
        bool hinge = joints.GetKind(joint) == JointKindType.Hinge;
        float unit = 1;
        if (hinge)
        {
            unit = 1 / Degrees;
        }

        writer.WriteStartObject();
        if (hinge)
        {
            writer.WriteString("type", "hinge");
        }
        else
        {
            writer.WriteString("type", "slider");
        }

        Entity parent = joints.GetParent(joint);
        if (!parent.IsNone)
        {
            EntityId parentId = _names.GetId(parent);
            writer.WriteString("parent", parentId.ToString());
        }

        if (hinge)
        {
            PhysicsScenes.WriteVector(writer, "point", point);
        }

        PhysicsScenes.WriteVector(writer, "axis", axis);
        writer.WriteNumber("min", min * unit);
        writer.WriteNumber("max", max * unit);
        writer.WriteNumber("maxForce", limit);
        writer.WriteNumber("target", joints.GetTarget(joint) * unit);
        writer.WriteNumber("speed", joints.GetSpeed(joint) * unit);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        JointHandle joint = Get(entity);
        return !joint.IsNone && _physics.Joints.Contains(joint);
    }

    public override void Remove(Entity entity)
    {
        JointHandle joint = Get(entity);
        if (!joint.IsNone)
        {
            _physics.Joints.Remove(joint);
            _joints.Remove(entity);
        }
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!Has(entity))
            {
                continue;
            }

            JointHandle joint = _joints.Get(entity);
            writer.Write(names.GetId(entity));
            writer.Write(_physics.Joints.GetTarget(joint));
            writer.Write(_physics.Joints.GetSpeed(joint));
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            float target = reader.ReadNumber();
            float speed = reader.ReadNumber();
            Entity entity = names.Find(id);
            if (entity.IsNone || !Has(entity))
            {
                continue;
            }

            _physics.Joints.SetTarget(_joints.Get(entity), target, speed);
        }
    }
}
