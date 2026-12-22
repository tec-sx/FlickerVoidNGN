using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Traits;

namespace Straylight.Extensions.Gameplay.Character.Warps;

/// <summary>
/// Leans the character into its turns, as hard as its speed and turn rate push it outward, and forward up a slope and back down
/// one, from the ground under its feet; within a limit, shared evenly among its joints, and easing toward a new lean.
/// </summary>
public sealed class LeanNode : PoseNode
{
    private const int PosePin = 0;
    private const int WeightPin = 1;
    private const int RollSlot = 0;
    private const int PitchSlot = 1;
    private const int StartedSlot = 2;
    private const float Gravity = 9.81f;

    private readonly CharacterTrait _trait;

    /// <summary>A node reading what <paramref name="trait"/> found and keeps.</summary>
    public LeanNode(CharacterTrait trait)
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

    public float Weight = 1;

    /// <summary>The joints that lean, sharing it evenly.</summary>
    public List<string> Joints = new List<string>(new string[] { "pelvis" });

    /// <summary>The most it leans either way, in degrees.</summary>
    public float MaxAngle = 12;

    /// <summary>How much of the lean a turn asks for it takes.</summary>
    public float Steer = 1;

    /// <summary>How much of the ground's slope it leans with.</summary>
    public float Slope = 0.5f;

    /// <summary>The seconds a new lean takes to come most of the way in; 0 leans at once.</summary>
    public float Smoothing = 0.2f;

    protected override int MemorySize
    {
        get
        {
            return 3;
        }
    }

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return new GraphPin[] { GraphPin.Pose("Pose"), GraphPin.Value("Weight", Weight) };
        }
    }

    protected override object? Compile(GraphCompileContext context)
    {
        int[] joints = new int[Joints.Count];
        for (int index = 0; index < Joints.Count; index++)
        {
            int joint = context.Skeleton.Find(Joints[index]);
            if (joint < 0)
            {
                throw context.Error("leans the joint " + Joints[index] + ", which the skeleton hasn't.");
            }

            joints[index] = joint;
        }

        return joints;
    }

    protected override void Update(NodeContext context)
    {
        context.Read(PosePin);
        ProceduralInputs inputs = context.Inputs;
        float limit = float.DegreesToRadians(MaxAngle);
        Vector3 velocity = inputs.Velocity;
        Vector3 flat = new Vector3(velocity.X, 0, velocity.Z);
        float speed = flat.Length() / inputs.UnitsPerMetre;
        float outward = speed * inputs.TurnRate * Steer;
        float roll = Math.Clamp(-MathF.Atan(outward / Gravity), -limit, limit);
        FeetState? feet = _trait.FindFeet(inputs);
        float pitch = Math.Clamp(FindSlope(feet) * Slope, -limit, limit);
        Span<float> memory = context.Memory;
        if (memory[StartedSlot] < 0.5f || Smoothing <= 0)
        {
            memory[RollSlot] = roll;
            memory[PitchSlot] = pitch;
            memory[StartedSlot] = 1;
            return;
        }

        float share = 1 - MathF.Exp(-MathF.Abs(context.DeltaTime) / Smoothing);
        memory[RollSlot] += (roll - memory[RollSlot]) * share;
        memory[PitchSlot] += (pitch - memory[PitchSlot]) * share;
    }

    protected override void Evaluate(NodeContext context)
    {
        context.CopyToOutput(PosePin);
        int[] joints = context.Data<int[]>();
        if (joints.Length == 0)
        {
            return;
        }

        float weight = Math.Clamp(context.Value(WeightPin), 0, 1);
        Span<float> memory = context.Memory;
        float roll = memory[RollSlot] * weight / joints.Length;
        float pitch = memory[PitchSlot] * weight / joints.Length;
        if (roll == 0 && pitch == 0)
        {
            return;
        }

        ModelPose model = context.Model;
        model.Read(context.Output);
        Quaternion rolling = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll);
        Quaternion pitching = Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch);
        Quaternion turn = pitching * rolling;
        foreach (int joint in joints)
        {
            model.Rotate(joint, turn);
        }
    }

    /// <summary>How steeply the ground under the feet rises ahead, in radians, from the normals found; 0 without ground.</summary>
    private static float FindSlope(FeetState? feet)
    {
        if (feet is null)
        {
            return 0;
        }

        Vector3 normal = Vector3.Zero;
        foreach (GroundHit hit in feet.Ground)
        {
            if (hit.Found)
            {
                normal += hit.Normal;
            }
        }

        if (normal.LengthSquared() < 1e-8f)
        {
            return 0;
        }

        Vector3 unit = Vector3.Normalize(normal);
        return MathF.Asin(Math.Clamp(-unit.Z, -1, 1));
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Weight = reader.ReadFloat(data, "weight", Weight, 0, 1);
        Joints = reader.ReadStringList(data, "joints", Joints);
        MaxAngle = reader.ReadFloat(data, "maxAngle", MaxAngle, 0, 90);
        Steer = reader.ReadFloat(data, "steer", Steer, 0, 10);
        Slope = reader.ReadFloat(data, "slope", Slope, -10, 10);
        Smoothing = reader.ReadFloat(data, "smoothing", Smoothing, 0, 60);
    }
}
