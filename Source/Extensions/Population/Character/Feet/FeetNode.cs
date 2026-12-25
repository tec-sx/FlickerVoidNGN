using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Animation;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Graphs.Nodes;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Animation.Traits;

namespace Straylight.Extensions.Character.Feet;

/// <summary>
/// Stands the character's feet on the ground the game found under them: each foot keeps its height above the floor it was
/// animated on, the pelvis lowers for a foot below the floor, a planted foot holds its place in the world while the body moves
/// and tilts with the slope; the changes ease in and out. The legs are the character file's feet; a four-legged character's
/// forelegs stand the same way, the chest they hang from lowering for them as the pelvis does for the legs.
/// </summary>
public sealed class FeetNode : ProceduralNode
{
    private const int StartedSlot = 0;
    private const int PelvisSlot = 1;
    private const int ChestSlot = 2;
    private const int OffSlot = 3;
    private const int FootSlots = 4;
    private const int FootSize = 6;
    private const int Offset = 0;
    private const int Locked = 1;
    private const int LockX = 2;
    private const int LockY = 3;
    private const int LockZ = 4;
    private const int LockedFor = 5;

    /// <summary>The squared distance, in square metres, under which a foot is where its goal is and its leg is not solved (a tenth of a millimetre).</summary>
    private const float Still = 1e-8f;

    /// <summary>The up of ground level enough that a foot is not tilted.</summary>
    private const float Level = 0.99999f;

    private readonly CharacterTrait _trait;

    /// <summary>A node reading what <paramref name="trait"/> found and keeps.</summary>
    public FeetNode(CharacterTrait trait)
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

    /// <summary>How high above its rest height a foot may be, in metres, and still be planted.</summary>
    public float PlantHeight = 0.05f;

    /// <summary>The seconds a change of ground takes to come most of the way in.</summary>
    public float Smoothing = 0.08f;

    /// <summary>How far above or below the floor ground may be, in metres, for a foot to stand on it.</summary>
    public float MaxStep = 0.5f;

    /// <summary>How far a locked foot may be from where the animation puts it, in metres, before it lets go.</summary>
    public float LockDrift = 0.3f;

    /// <summary>The seconds the feet take to ease out as they turn off past their distance, and back in.</summary>
    public float FadeSeconds = 0.25f;

    /// <summary>How high above its rest height a foot stops tilting with the slope, in metres; 0 tilts it at any height.</summary>
    public float AlignHeight = 0.25f;

    protected override int MemorySize
    {
        get
        {
            return FootSlots + (FeetState.MostFeet * FootSize);
        }
    }

    protected override void Modify(NodeContext context, ActorRig rig, ModelPose model, float weight)
    {
        CharacterRigging? rigging = _trait.FindRigging(rig);
        ProceduralInputs inputs = context.Inputs;
        FeetState? state = _trait.FindFeet(inputs);
        if (rigging is null || rigging.Feet is null || state is null)
        {
            return;
        }

        RigFeet feet = rigging.Feet;
        Span<float> memory = context.Memory;
        float off = Fade(memory[OffSlot], state.Off, context.DeltaTime);
        memory[OffSlot] = off;
        if (off >= 1)
        {
            memory[StartedSlot] = 0;
            state.HasFeet = false;
            return;
        }

        weight *= 1 - off;
        ReadOnlySpan<JointTransform> rest = context.Body.Skeleton.ModelRestPose;
        float metre = inputs.UnitsPerMetre;
        bool started = memory[StartedSlot] > 0.5f;
        float share = 1;
        if (started && Smoothing > 0)
        {
            share = 1 - MathF.Exp(-MathF.Abs(context.DeltaTime) / Smoothing);
        }

        int count = feet.Count;
        Span<Vector3> goals = stackalloc Vector3[FeetState.MostFeet];
        Span<float> lifts = stackalloc float[FeetState.MostFeet];
        float lowest = 0;
        float lowestFront = 0;
        for (int foot = 0; foot < count; foot++)
        {
            RigLimb leg = feet.GetLeg(foot);
            Span<float> slots = memory.Slice(FootSlots + (foot * FootSize), FootSize);
            Vector3 end = model.GetPosition(leg.End);
            lifts[foot] = end.Y - rest[leg.End].Translation.Y;
            float wanted = FindGround(state.Ground[foot], feet.Floor, MaxStep * metre);
            slots[Offset] += (wanted - slots[Offset]) * share;
            goals[foot] = end + (Vector3.UnitY * slots[Offset]);
            if (foot >= FeetState.FrontLeft)
            {
                lowestFront = MathF.Min(lowestFront, slots[Offset]);
            }
            else
            {
                lowest = MathF.Min(lowest, slots[Offset]);
            }
        }

        memory[PelvisSlot] += (lowest - memory[PelvisSlot]) * share;
        memory[ChestSlot] += (lowestFront - memory[ChestSlot]) * share;
        memory[StartedSlot] = 1;
        for (int foot = 0; foot < count; foot++)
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
            Lower(model, feet, goals, memory, weight);
        }

        for (int foot = 0; foot < count; foot++)
        {
            RigLimb leg = feet.GetLeg(foot);
            Vector3 apart = goals[foot] - model.GetPosition(leg.End);
            if (apart.LengthSquared() > Still * metre * metre)
            {
                LimbReach.Reach(model, leg, goals[foot], Quaternion.Identity, false, weight, rest);
            }

            GroundHit ground = state.Ground[foot];
            if (feet.Align && ground.Found && ground.Normal.Y < Level)
            {
                float tilt = weight;
                if (AlignHeight > 0)
                {
                    tilt *= Math.Clamp(1 - (lifts[foot] / (AlignHeight * metre)), 0, 1);
                }

                Quaternion slope = LimbSolver.FromTo(Vector3.UnitY, ground.Normal);
                Quaternion turn = Quaternion.Slerp(Quaternion.Identity, slope, tilt);
                model.Rotate(leg.End, turn);
            }

            state.Feet[foot] = model.GetPosition(leg.End);
        }

        state.HasFeet = true;
    }

    /// <summary>
    /// Lowers the pelvis for the legs and a four-legged character's chest for its forelegs, the chest only as far as lowering the
    /// pelvis has not taken it already.
    /// </summary>
    private static void Lower(ModelPose model, RigFeet feet, ReadOnlySpan<Vector3> goals, Span<float> memory, float weight)
    {
        bool forelegs = feet.Count == FeetState.MostFeet;
        float before = 0;
        if (forelegs)
        {
            before = model.GetPosition(feet.Chest).Y;
        }

        feet.LowerPelvis(model, goals, memory[PelvisSlot] * weight, weight);
        if (!forelegs)
        {
            return;
        }

        float moved = model.GetPosition(feet.Chest).Y - before;
        float drop = MathF.Min(0, (memory[ChestSlot] * weight) - moved);
        Vector3 left = goals[FeetState.FrontLeft];
        Vector3 right = goals[FeetState.FrontRight];
        LimbReach.Lower(model, feet.Chest, feet.FrontLeft!, feet.FrontRight!, left, right, drop, weight);
    }

    /// <summary>How far above the floor at <paramref name="floor"/> the ground is, or 0 when none was found within <paramref name="reach"/>.</summary>
    private static float FindGround(in GroundHit ground, float floor, float reach)
    {
        float height = ground.Point.Y - floor;
        if (!ground.Found || MathF.Abs(height) > reach)
        {
            return 0;
        }

        return height;
    }

    /// <summary>
    /// Holds a planted foot where it was planted in the world, keeping the goal's height, until it lifts or drifts too far from
    /// the animation; then it eases back to the animation, and a foot on the ground is planted anew there.
    /// </summary>
    private Vector3 Lock(NodeContext context, ProceduralInputs inputs, Span<float> slots, Vector3 goal, bool planted, float metre)
    {
        Vector3 locked = inputs.ToSkeleton(new Vector3(slots[LockX], slots[LockY], slots[LockZ]));
        float amount = slots[Locked];
        Vector3 apart = locked - goal;
        apart.Y = 0;
        float most = LockDrift * metre;
        float drift = apart.Length();
        if (planted && (amount <= 0 || (amount >= 1 && drift <= most)))
        {
            if (amount <= 0)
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

        // Whoever was put elsewhere at once has no foot left behind.
        if (drift > most)
        {
            amount *= most / drift;
        }

        float x = goal.X + ((locked.X - goal.X) * amount);
        float z = goal.Z + ((locked.Z - goal.Z) * amount);
        return new Vector3(x, goal.Y, z);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        base.ReadFields(data, reader);
        PlantHeight = reader.ReadFloat(data, "plantHeight", PlantHeight, 0, 10);
        Smoothing = reader.ReadFloat(data, "smoothing", Smoothing, 0, 60);
        MaxStep = reader.ReadFloat(data, "maxStep", MaxStep, 0, 10);
        LockDrift = reader.ReadFloat(data, "lockDrift", LockDrift, 0, 10);
        AlignHeight = reader.ReadFloat(data, "alignHeight", AlignHeight, 0, 10);
        FadeSeconds = reader.ReadFloat(data, "fadeSeconds", FadeSeconds, 0, 60);
    }

    /// <summary>How far off the feet are, 0 on to 1 off, after <paramref name="seconds"/> more toward <paramref name="turningOff"/>.</summary>
    private float Fade(float off, bool turningOff, float seconds)
    {
        float step = 1;
        if (FadeSeconds > 0)
        {
            step = MathF.Abs(seconds) / FadeSeconds;
        }

        if (turningOff)
        {
            return MathF.Min(1, off + step);
        }

        return MathF.Max(0, off - step);
    }
}
