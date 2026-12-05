using System.Numerics;

using FlickerVoid.Engine.Animation.Procedural;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Engine.Animation.Graphs.Nodes;

/// <summary>
/// Stands the character's feet on the ground the game found under them: each foot keeps its height above the floor it was
/// animated on, the pelvis lowers for a foot below the floor, a planted foot holds its place in the world while the body moves
/// and tilts with the slope; the changes ease in and out. The legs are the character file's feet.
/// </summary>
public sealed class FeetNode : ProceduralNode
{
    private const int StartedSlot = 0;
    private const int PelvisSlot = 1;
    private const int FootSlots = 2;
    private const int FootSize = 6;
    private const int Offset = 0;
    private const int Locked = 1;
    private const int LockX = 2;
    private const int LockY = 3;
    private const int LockZ = 4;
    private const int LockedFor = 5;

    /// <summary>How high above its rest height a foot may be, in metres, and still be planted.</summary>
    public float PlantHeight { get; set; } = 0.05f;

    /// <summary>The seconds a change of ground takes to come most of the way in.</summary>
    public float Smoothing { get; set; } = 0.08f;

    /// <summary>How far above or below the floor ground may be, in metres, for a foot to stand on it.</summary>
    public float MaxStep { get; set; } = 0.5f;

    /// <summary>How far a locked foot may be from where the animation puts it, in metres, before it lets go.</summary>
    public float LockDrift { get; set; } = 0.3f;

    /// <summary>How high above its rest height a foot stops tilting with the slope, in metres.</summary>
    public float AlignHeight { get; set; } = 0.25f;

    protected internal override int MemorySize => FootSlots + (2 * FootSize);

    protected override void Modify(NodeContext context, CharacterRig rig, ModelPose model, float weight)
    {
        RigFeet? feet = rig.Feet;
        if (feet is null)
        {
            return;
        }

        ProceduralInputs inputs = context.Inputs;
        ReadOnlySpan<JointTransform> rest = context.Body.Skeleton.ModelRestPose;
        Span<float> memory = context.Memory;
        float metre = inputs.UnitsPerMetre;
        bool started = memory[StartedSlot] > 0.5f;
        float share = 1;
        if (started && Smoothing > 0)
        {
            share = 1 - MathF.Exp(-MathF.Abs(context.DeltaTime) / Smoothing);
        }

        Span<Vector3> goals = stackalloc Vector3[2];
        Span<float> lifts = stackalloc float[2];
        float lowest = 0;
        for (int foot = 0; foot < 2; foot++)
        {
            RigLimb leg = GetLeg(feet, foot);
            Span<float> slots = memory.Slice(FootSlots + (foot * FootSize), FootSize);
            Vector3 end = model.GetPosition(leg.End);
            lifts[foot] = end.Y - rest[leg.End].Translation.Y;
            float wanted = FindGround(inputs.Ground[foot], MaxStep * metre);
            slots[Offset] += (wanted - slots[Offset]) * share;
            goals[foot] = end + (Vector3.UnitY * slots[Offset]);
            lowest = MathF.Min(lowest, slots[Offset]);
        }

        memory[PelvisSlot] += (lowest - memory[PelvisSlot]) * share;
        memory[StartedSlot] = 1;
        for (int foot = 0; foot < 2; foot++)
        {
            if (feet.Lock)
            {
                Span<float> slots = memory.Slice(FootSlots + (foot * FootSize), FootSize);
                bool planted = lifts[foot] < PlantHeight * metre;
                goals[foot] = Lock(context, inputs, slots, goals[foot], planted, metre);
            }
        }

        if (feet.LowersPelvis)
        {
            LimbReach.LowerPelvis(model, feet, goals, memory[PelvisSlot] * weight, weight);
        }
        for (int foot = 0; foot < 2; foot++)
        {
            RigLimb leg = GetLeg(feet, foot);
            LimbReach.Reach(model, leg, goals[foot], Quaternion.Identity, false, weight, rest);
            GroundHit ground = inputs.Ground[foot];
            if (feet.Align && ground.Found)
            {
                float tilt = weight * Math.Clamp(1 - (lifts[foot] / (AlignHeight * metre)), 0, 1);
                Quaternion slope = LimbSolver.FromTo(Vector3.UnitY, ground.Normal);
                Quaternion turn = Quaternion.Slerp(Quaternion.Identity, slope, tilt);
                model.Rotate(leg.End, turn);
            }

            inputs.Feet[foot] = model.GetPosition(leg.End);
        }

        inputs.HasFeet = true;
    }

    private static RigLimb GetLeg(RigFeet feet, int foot) => foot == ProceduralInputs.Left ? feet.Left : feet.Right;

    /// <summary>How far above the floor the ground is, or 0 when none was found within <paramref name="reach"/>.</summary>
    private static float FindGround(in GroundHit ground, float reach)
    {
        if (!ground.Found || MathF.Abs(ground.Point.Y) > reach)
        {
            return 0;
        }

        return ground.Point.Y;
    }

    /// <summary>
    /// Holds a planted foot where it was planted in the world, keeping the goal's height, until it lifts or drifts too far from
    /// the animation; a lifted foot eases back to the animation.
    /// </summary>
    private Vector3 Lock(NodeContext context, ProceduralInputs inputs, Span<float> slots, Vector3 goal, bool planted, float metre)
    {
        Vector3 locked = inputs.ToSkeleton(new Vector3(slots[LockX], slots[LockY], slots[LockZ]));
        float amount = slots[Locked];
        if (planted)
        {
            Vector3 apart = locked - goal;
            apart.Y = 0;
            if (amount <= 0 || apart.Length() > LockDrift * metre)
            {
                Vector3 world = inputs.ToWorld(goal);
                slots[LockX] = world.X;
                slots[LockY] = world.Y;
                slots[LockZ] = world.Z;
                slots[LockedFor] = 0;
                locked = goal;
            }

            slots[LockedFor] += MathF.Abs(context.DeltaTime);
            amount = 1;
        }
        else if (Smoothing > 0)
        {
            amount = MathF.Max(0, amount - (MathF.Abs(context.DeltaTime) / Smoothing));
        }
        else
        {
            amount = 0;
        }

        slots[Locked] = amount;
        if (amount <= 0)
        {
            return goal;
        }

        float x = goal.X + ((locked.X - goal.X) * amount);
        float z = goal.Z + ((locked.Z - goal.Z) * amount);
        return new Vector3(x, goal.Y, z);
    }

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        base.Report(context, report);
        if (!Changed(context) || context.Rig!.Feet is null)
        {
            return;
        }

        Span<float> memory = context.Memory;
        bool left = DescribeFoot(memory, ProceduralInputs.Left, out string leftText);
        bool right = DescribeFoot(memory, ProceduralInputs.Right, out string rightText);
        report.Add("Left foot", leftText);
        report.Add("Right foot", rightText);
        float metre = context.Inputs.UnitsPerMetre;
        float centimetres = metre > 0 ? memory[PelvisSlot] / metre * 100 : 0;
        report.Add("Pelvis", centimetres.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " cm");
        report.Summary = (left, right) switch
        {
            (true, true) => "both locked",
            (true, false) => "left locked",
            (false, true) => "right locked",
            _ => "free",
        };
    }

    private static bool DescribeFoot(Span<float> memory, int foot, out string text)
    {
        Span<float> slots = memory.Slice(FootSlots + (foot * FootSize), FootSize);
        bool locked = slots[Locked] >= 1;
        text = locked ? "locked " + ReportText.Seconds(slots[LockedFor]) : "free";
        return locked;
    }
}
