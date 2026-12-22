using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Extensions.Gameplay.Character.Warps;

/// <summary>
/// Bends a straight walk along the curve the character turns on, from its speed and turn rate: each foot moves from beside the
/// straight line to as far along the circle and as far to its side, and turns as far as the circle has turned where it stands,
/// within a limit; the pelvis comes down where a leg would not reach. A turn on the spot is left to the animation.
/// </summary>
public sealed class SteeringWarpNode : ProceduralNode
{
    private readonly CharacterTrait _trait;

    /// <summary>A node reading what <paramref name="trait"/> found and keeps.</summary>
    public SteeringWarpNode(CharacterTrait trait)
    {
        _trait = trait;
    }

    /// <summary>The most a foot turns either way, in degrees.</summary>
    public float MaxAngle = 30;

    /// <summary>The slowest the character moves, in metres a second, for its turn to bend the walk.</summary>
    public float MinSpeed = 0.1f;

    protected override void Modify(NodeContext context, ActorRig rig, ModelPose model, float weight)
    {
        RigFeet? feet = FindLegs(rig);
        ProceduralInputs inputs = context.Inputs;
        Vector3 velocity = inputs.Velocity;
        Vector3 flat = new Vector3(velocity.X, 0, velocity.Z);
        float speed = flat.Length();
        if (feet is null || speed < MinSpeed * inputs.UnitsPerMetre || MathF.Abs(inputs.TurnRate) < 1e-5f)
        {
            return;
        }

        float curvature = inputs.TurnRate / speed;
        Vector3 way = flat / speed;
        Vector3 left = Vector3.Cross(Vector3.UnitY, way);
        Vector3 pelvis = model.GetPosition(feet.Pelvis);
        float limit = float.DegreesToRadians(MaxAngle);
        Span<Vector3> goals = stackalloc Vector3[2];
        Span<Quaternion> turns = stackalloc Quaternion[2];
        for (int foot = 0; foot < 2; foot++)
        {
            RigLimb leg = foot == FeetState.Left ? feet.Left : feet.Right;
            Vector3 end = model.GetPosition(leg.End);
            Vector3 offset = end - pelvis;
            float along = Vector3.Dot(offset, way);
            float aside = Vector3.Dot(offset, left);
            float angle = Math.Clamp(curvature * along, -limit, limit) * weight;
            Quaternion rotation = model.GetRotation(leg.End);
            if (MathF.Abs(angle) < 1e-6f)
            {
                goals[foot] = end;
                turns[foot] = rotation;
                continue;
            }

            float radius = along / angle;
            float sine = MathF.Sin(angle);
            float cosine = MathF.Cos(angle);
            float forward = (radius * sine) - (aside * sine);
            float side = (radius * (1 - cosine)) + (aside * cosine);
            Vector3 moved = (way * (forward - along)) + (left * (side - aside));
            goals[foot] = end + moved;
            Quaternion yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
            turns[foot] = yaw * rotation;
        }

        if (feet.LowersPelvis)
        {
            feet.LowerPelvis(model, goals, 0, 1);
        }

        ReadOnlySpan<JointTransform> rest = context.Body.Skeleton.ModelRestPose;
        LimbReach.Reach(model, feet.Left, goals[0], turns[0], true, 1, rest);
        LimbReach.Reach(model, feet.Right, goals[1], turns[1], true, 1, rest);
    }

    /// <summary>The legs the trait found on the rig; null without feet.</summary>
    private RigFeet? FindLegs(ActorRig rig)
    {
        CharacterRigging? rigging = _trait.FindRigging(rig);
        if (rigging is null)
        {
            return null;
        }

        return rigging.Feet;
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        base.ReadFields(data, reader);
        MaxAngle = reader.ReadFloat(data, "maxAngle", MaxAngle, 0, 180);
        MinSpeed = reader.ReadFloat(data, "minSpeed", MinSpeed, 0, 1000);
    }
}
