using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// Stands a walk made on flat ground on the slope the game found under the feet: the ground's mean normal tilts a plane through
/// the character's feet, each foot keeps its height above that plane and rolls with it, and the pelvis comes down where a leg would
/// not reach; one plane for both feet, lighter than the feet's own rays, within a limit, and easing toward a new slope.
/// </summary>
public sealed class SlopeWarpNode : ProceduralNode
{
    private const int StartedSlot = 0;
    private const int NormalSlot = 1;

    /// <summary>The steepest slope it warps to, in degrees.</summary>
    public float MaxAngle { get; set; } = 35;

    /// <summary>The seconds a new slope takes to come most of the way in; 0 warps to it at once.</summary>
    public float Smoothing { get; set; } = 0.15f;

    protected internal override int MemorySize => 4;

    protected internal override void Update(NodeContext context)
    {
        base.Update(context);
        Vector3 wanted = FindNormal(context.Inputs, float.DegreesToRadians(MaxAngle));
        Span<float> memory = context.Memory;
        Vector3 normal = new(memory[NormalSlot], memory[NormalSlot + 1], memory[NormalSlot + 2]);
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

    protected override void Modify(NodeContext context, CharacterRig rig, ModelPose model, float weight)
    {
        RigFeet? feet = rig.Feet;
        Span<float> memory = context.Memory;
        Vector3 normal = new(memory[NormalSlot], memory[NormalSlot + 1], memory[NormalSlot + 2]);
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
            RigLimb leg = foot == ProceduralInputs.Left ? feet.Left : feet.Right;
            Vector3 end = model.GetPosition(leg.End);
            float rise = -((normal.X * end.X) + (normal.Z * end.Z)) / normal.Y;
            goals[foot] = end + (Vector3.UnitY * (rise * weight));
            Quaternion rotation = model.GetRotation(leg.End);
            turns[foot] = tilt * rotation;
        }

        if (feet.LowersPelvis)
        {
            LimbReach.LowerPelvis(model, feet, goals, 0, 1);
        }

        ReadOnlySpan<JointTransform> rest = context.Body.Skeleton.ModelRestPose;
        LimbReach.Reach(model, feet.Left, goals[0], turns[0], feet.Align, 1, rest);
        LimbReach.Reach(model, feet.Right, goals[1], turns[1], feet.Align, 1, rest);
    }

    /// <summary>The mean of the ground's normals found under the feet, no steeper than <paramref name="limit"/>; up without ground.</summary>
    private static Vector3 FindNormal(ProceduralInputs inputs, float limit)
    {
        Vector3 sum = Vector3.Zero;
        foreach (GroundHit hit in inputs.Ground)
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

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        base.Report(context, report);
        if (!Changed(context))
        {
            return;
        }

        float up = Math.Clamp(context.Memory[NormalSlot + 1], -1, 1);
        string slope = ReportText.Degrees(MathF.Acos(up));
        report.Summary = $"slope {slope}";
        report.Add("Slope", slope);
    }
}
