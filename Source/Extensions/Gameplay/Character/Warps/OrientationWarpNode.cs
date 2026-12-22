using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Extensions.Gameplay.Character.Warps;

/// <summary>
/// Turns the character's lower body toward the way it moves while its upper body keeps facing ahead, so one forward clip walks in
/// any direction up to a limit: the pelvis turns by the direction, in degrees, and the spine's joints turn back between them, and
/// the root motion turns with the legs. The turn eases toward a new direction.
/// </summary>
public sealed class OrientationWarpNode : PoseNode
{
    private const int PosePin = 0;
    private const int WeightPin = 1;
    private const int DirectionPin = 2;
    private const int AngleSlot = 0;
    private const int StartedSlot = 1;

    private readonly CharacterTrait _trait;

    /// <summary>A node reading what <paramref name="trait"/> found and keeps.</summary>
    public OrientationWarpNode(CharacterTrait trait)
    {
        _trait = trait;
    }

    public float Weight = 1;

    /// <summary>The way the character moves from where it faces, in degrees, positive to its left, when the pin is not linked.</summary>
    public float Direction;

    /// <summary>The most the lower body turns, in degrees.</summary>
    public float MaxAngle = 90;

    /// <summary>The seconds the turn takes to come most of the way to a new direction; 0 turns at once.</summary>
    public float Smoothing = 0.1f;

    public string Pelvis = "pelvis";

    /// <summary>The joints that turn the upper body back, sharing the turn evenly.</summary>
    public List<string> Spine = new List<string>(new string[] { "spine_01", "spine_02", "spine_03" });

    protected override int MemorySize
    {
        get
        {
            return 2;
        }
    }

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return new GraphPin[] { GraphPin.Pose("Pose"), GraphPin.Value("Weight", Weight), GraphPin.Value("Direction", Direction) };
        }
    }

    protected override object? Compile(GraphCompileContext context)
    {
        int pelvis = context.Skeleton.Find(Pelvis);
        if (pelvis < 0)
        {
            throw context.Error("turns the pelvis " + Pelvis + ", which the skeleton hasn't.");
        }

        int[] joints = new int[Spine.Count + 1];
        joints[0] = pelvis;
        for (int index = 0; index < Spine.Count; index++)
        {
            int joint = context.Skeleton.Find(Spine[index]);
            if (joint < 0)
            {
                throw context.Error("turns the spine joint " + Spine[index] + ", which the skeleton hasn't.");
            }

            joints[index + 1] = joint;
        }

        return joints;
    }

    protected override void Update(NodeContext context)
    {
        context.Read(PosePin);
        float limit = float.DegreesToRadians(MaxAngle);
        float direction = float.DegreesToRadians(context.Value(DirectionPin));
        float wanted = Math.Clamp(direction, -limit, limit);
        Span<float> memory = context.Memory;
        if (memory[StartedSlot] < 0.5f || Smoothing <= 0)
        {
            memory[AngleSlot] = wanted;
            memory[StartedSlot] = 1;
        }
        else
        {
            float share = 1 - MathF.Exp(-MathF.Abs(context.DeltaTime) / Smoothing);
            memory[AngleSlot] += (wanted - memory[AngleSlot]) * share;
        }

        float angle = memory[AngleSlot] * Math.Clamp(context.Value(WeightPin), 0, 1);
        JointTransform motion = context.RootMotion;
        if (angle != 0 && motion.Translation != Vector3.Zero)
        {
            Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
            Vector3 turned = Vector3.Transform(motion.Translation, turn);
            context.RootMotion = new JointTransform(motion.Rotation, turned, motion.Scale);
        }
    }

    protected override void Evaluate(NodeContext context)
    {
        context.CopyToOutput(PosePin);
        float angle = context.Memory[AngleSlot] * Math.Clamp(context.Value(WeightPin), 0, 1);
        if (angle == 0)
        {
            return;
        }

        int[] joints = context.Data<int[]>();
        ModelPose model = context.Model;
        model.Read(context.Output);
        Quaternion legs = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
        model.Rotate(joints[0], legs);
        if (joints.Length == 1)
        {
            return;
        }

        Quaternion back = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -angle / (joints.Length - 1));
        for (int index = 1; index < joints.Length; index++)
        {
            model.Rotate(joints[index], back);
        }
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Weight = reader.ReadFloat(data, "weight", Weight, 0, 1);
        Direction = reader.ReadFloat(data, "direction", Direction);
        MaxAngle = reader.ReadFloat(data, "maxAngle", MaxAngle, 0, 180);
        Smoothing = reader.ReadFloat(data, "smoothing", Smoothing, 0, 60);
        Pelvis = reader.ReadString(data, "pelvis", Pelvis);
        Spine = reader.ReadStringList(data, "spine", Spine);
    }
}
