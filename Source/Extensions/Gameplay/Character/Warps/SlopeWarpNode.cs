using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Traits;

namespace Straylight.Extensions.Gameplay.Character.Warps;

/// <summary>
/// Stands a walk made on flat ground on the slope the game found under the feet: the ground's mean normal tilts a plane through
/// the character's feet, each foot keeps its height above that plane and rolls with it, and the pelvis comes down where a leg would
/// not reach; one plane for both feet, lighter than the feet's own rays, within a limit, and easing toward a new slope.
/// </summary>
public sealed class SlopeWarpNode : ProceduralNode
{
    private const int StartedSlot = 0;
    private const int NormalSlot = 1;

    private readonly CharacterTrait _trait;

    /// <summary>A node reading what <paramref name="trait"/> found and keeps.</summary>
    public SlopeWarpNode(CharacterTrait trait)
    {
        _trait = trait;
    }

    protected override ActorTrait? NeededTrait
    {
        get
        {
            return _trait;
        }
    }

    /// <summary>The steepest slope it warps to, in degrees.</summary>
    public float MaxAngle = 35;

    /// <summary>The seconds a new slope takes to come most of the way in; 0 warps to it at once.</summary>
    public float Smoothing = 0.15f;

    protected override int MemorySize
    {
        get
        {
            return 4;
        }
    }

    protected override void Update(NodeContext context)
    {
        base.Update(context);
        FeetState? feet = _trait.FindFeet(context.Inputs);
        Vector3 wanted = FindNormal(feet, float.DegreesToRadians(MaxAngle));
        Span<float> memory = context.Memory;
        Vector3 normal = new Vector3(memory[NormalSlot], memory[NormalSlot + 1], memory[NormalSlot + 2]);
        if (memory[StartedSlot] < 0.5f || Smoothing <= 0)
        {
            normal = wanted;
            memory[StartedSlot] = 1;
        }
        else
        {
            float share = 1 - MathF.Exp(-MathF.Abs(context.DeltaTime) / Smoothing);
            Vector3 eased = Vector3.Lerp(normal, wanted, share);
            normal = Vector3.Normalize(eased);
        }

        memory[NormalSlot] = normal.X;
        memory[NormalSlot + 1] = normal.Y;
        memory[NormalSlot + 2] = normal.Z;
    }

    protected override void Modify(NodeContext context, ActorRig rig, ModelPose model, float weight)
    {
        RigFeet? feet = FindLegs(rig);
        Span<float> memory = context.Memory;
        Vector3 normal = new Vector3(memory[NormalSlot], memory[NormalSlot + 1], memory[NormalSlot + 2]);
        if (feet is null || normal.Y >= 1 - 1e-7f || normal.Y <= 0)
        {
            return;
        }

        Quaternion slope = LimbSolver.FromTo(Vector3.UnitY, normal);
        Quaternion tilt = Quaternion.Slerp(Quaternion.Identity, slope, weight);
        Span<Vector3> goals = stackalloc Vector3[2];
        Span<Quaternion> turns = stackalloc Quaternion[2];
        for (int foot = 0; foot < 2; foot++)
        {
            RigLimb leg = foot == FeetState.Left ? feet.Left : feet.Right;
            Vector3 end = model.GetPosition(leg.End);
            float rise = -((normal.X * end.X) + (normal.Z * end.Z)) / normal.Y;
            goals[foot] = end + (Vector3.UnitY * (rise * weight));
            Quaternion rotation = model.GetRotation(leg.End);
            turns[foot] = tilt * rotation;
        }

        if (feet.LowersPelvis)
        {
            feet.LowerPelvis(model, goals, 0, 1);
        }

        ReadOnlySpan<JointTransform> rest = context.Body.Skeleton.ModelRestPose;
        LimbReach.Reach(model, feet.Left, goals[0], turns[0], feet.Align, 1, rest);
        LimbReach.Reach(model, feet.Right, goals[1], turns[1], feet.Align, 1, rest);
    }

    /// <summary>The mean of the ground's normals found under the feet, no steeper than <paramref name="limit"/>; up without ground.</summary>
    private static Vector3 FindNormal(FeetState? feet, float limit)
    {
        if (feet is null)
        {
            return Vector3.UnitY;
        }

        Vector3 sum = Vector3.Zero;
        foreach (GroundHit hit in feet.Ground)
        {
            if (hit.Found)
            {
                sum += hit.Normal;
            }
        }

        if (sum.LengthSquared() < 1e-8f || sum.Y <= 0)
        {
            return Vector3.UnitY;
        }

        Vector3 normal = Vector3.Normalize(sum);
        float angle = MathF.Acos(Math.Clamp(normal.Y, -1, 1));
        if (angle <= limit)
        {
            return normal;
        }

        Quaternion slope = LimbSolver.FromTo(Vector3.UnitY, normal);
        Quaternion limited = Quaternion.Slerp(Quaternion.Identity, slope, limit / angle);
        return Vector3.Transform(Vector3.UnitY, limited);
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
        MaxAngle = reader.ReadFloat(data, "maxAngle", MaxAngle, 0, 90);
        Smoothing = reader.ReadFloat(data, "smoothing", Smoothing, 0, 60);
    }
}
