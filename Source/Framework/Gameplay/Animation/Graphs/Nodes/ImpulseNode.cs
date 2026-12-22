using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// Plays the impulses the game starts on the actor, such as a hit or a flinch: each joint the impulse names tips the way it
/// pushes, after its delay and by its share, and swings back and forth as a damped spring until it dies away.
/// </summary>
public sealed class ImpulseNode : ProceduralNode
{
    /// <summary>How many times a second a joint swings back and forth.</summary>
    public float Frequency = 2.5f;

    /// <summary>How fast the swing dies away; the swing is down to a third after 1 / Decay seconds.</summary>
    public float Decay = 5;

    /// <summary>The most a joint of share 1 tips at strength 1, in degrees.</summary>
    public float Angle = 20;

    protected override void Modify(NodeContext context, ActorRig rig, ModelPose model, float weight)
    {
        List<ActiveImpulse> active = context.State<List<ActiveImpulse>>();
        foreach (StartedImpulse started in context.Inputs.Impulses)
        {
            RigImpulse? impulse;
            if (rig.Impulses.TryGetValue(started.Name, out impulse))
            {
                Vector3 axis = FindAxis(started.Direction);
                active.Add(new ActiveImpulse(impulse, axis, started.Strength));
            }
        }

        float seconds = MathF.Abs(context.DeltaTime);
        float most = float.DegreesToRadians(Angle) * weight;
        float last = Decay > 0 ? 6 / Decay : 6;
        for (int index = active.Count - 1; index >= 0; index--)
        {
            ActiveImpulse impulse = active[index];
            impulse.Time += seconds;
            if (!Swing(impulse, model, most, last))
            {
                active.RemoveAt(index);
            }
        }
    }

    /// <summary>Tips the impulse's joints by their swing now; false once every joint's swing has died away.</summary>
    private bool Swing(ActiveImpulse active, ModelPose model, float most, float last)
    {
        RigImpulse impulse = active.Impulse;
        bool alive = false;
        for (int index = 0; index < impulse.Joints.Length; index++)
        {
            float time = active.Time - impulse.Delays[index];
            if (time < last)
            {
                alive = true;
            }

            if (time <= 0 || time >= last)
            {
                continue;
            }

            float swing = MathF.Sin(2 * MathF.PI * Frequency * time) * MathF.Exp(-Decay * time);
            float angle = most * active.Strength * impulse.Weights[index] * swing;
            Quaternion turn = Quaternion.CreateFromAxisAngle(active.Axis, angle);
            model.Rotate(impulse.Joints[index], turn);
        }

        return alive;
    }

    /// <summary>The axis a push that way tips an upright joint about, so its top leans with the push.</summary>
    private static Vector3 FindAxis(Vector3 direction)
    {
        Vector3 axis = Vector3.Cross(Vector3.UnitY, direction);
        if (axis.LengthSquared() < 1e-10f)
        {
            return Vector3.UnitX;
        }

        return Vector3.Normalize(axis);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        base.ReadFields(data, reader);
        Frequency = reader.ReadFloat(data, "frequency", Frequency);
        Decay = reader.ReadFloat(data, "decay", Decay);
        Angle = reader.ReadFloat(data, "angle", Angle);
    }
}
