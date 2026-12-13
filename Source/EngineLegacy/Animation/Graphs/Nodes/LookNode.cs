using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// Turns the character's look joints toward the game's target of its name, each by its share of the turn, within the look's yaw
/// and pitch limits, then the eyes straight at it; it eases toward a new aim and lets go of a target too far behind.
/// </summary>
public sealed class LookNode : ProceduralNode
{
    private const int YawSlot = 0;
    private const int PitchSlot = 1;
    private const int AmountSlot = 2;
    private const int StartedSlot = 3;

    /// <summary>The target a look node reads when it names no other.</summary>
    public const string DefaultTarget = AnimationTargets.Look;

    /// <summary>The name of the game's target the character looks at.</summary>
    public string Target { get; set; } = DefaultTarget;

    /// <summary>The seconds the look takes to come most of the way to a new aim; 0 turns at once.</summary>
    public float Smoothing { get; set; } = 0.15f;

    /// <summary>How far past the yaw limit a target may be, in degrees, before the look lets go of it.</summary>
    public float LetGo { get; set; } = 30;

    protected internal override int MemorySize => 4;

    protected override void Modify(NodeContext context, CharacterRig rig, ModelPose model, float weight)
    {
        RigLook? look = rig.Look;
        if (look is null)
        {
            return;
        }

        int head = FindHead(look, model);
        if (head < 0)
        {
            return;
        }

        ReadOnlySpan<JointTransform> rest = context.Body.Skeleton.ModelRestPose;
        Quaternion fromRest = model.GetRotation(head) * Quaternion.Conjugate(rest[head].Rotation);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, fromRest);
        Vector3 up = Vector3.Transform(Vector3.UnitY, fromRest);
        Vector3 left = Vector3.Cross(up, forward);
        bool aims = context.Inputs.TryGetTarget(Target, out RigTarget target);
        Span<float> memory = context.Memory;
        Ease(context, look, model.GetPosition(head), forward, up, left, aims, target, memory);
        float amount = memory[AmountSlot] * weight;
        if (amount <= 0)
        {
            return;
        }

        Quaternion yawing = Quaternion.CreateFromAxisAngle(up, memory[YawSlot] * amount);
        Vector3 yawedLeft = Vector3.Transform(left, yawing);
        Quaternion pitching = Quaternion.CreateFromAxisAngle(yawedLeft, -memory[PitchSlot] * amount);
        Quaternion turn = pitching * yawing;
        for (int index = 0; index < look.Joints.Length; index++)
        {
            Quaternion share = Quaternion.Slerp(Quaternion.Identity, turn, look.Shares[index]);
            model.Rotate(look.Joints[index], share);
        }

        if (aims)
        {
            AimEyes(look, model, rest, target.Position, amount);
        }
    }

    private static int FindHead(RigLook look, ModelPose model)
    {
        if (look.Joints.Length > 0)
        {
            return look.Joints[^1];
        }

        return model.Parents[look.Eyes[0]];
    }

    /// <summary>Brings the remembered yaw, pitch and amount toward the target's, or the amount toward 0 without one in reach.</summary>
    private void Ease(NodeContext context, RigLook look, Vector3 origin, Vector3 forward, Vector3 up, Vector3 left, bool aims, in RigTarget target, Span<float> memory)
    {
        float yaw = memory[YawSlot];
        float pitch = memory[PitchSlot];
        float amount = 0;
        if (aims)
        {
            Vector3 direction = target.Position - origin;
            float ahead = Vector3.Dot(direction, forward);
            float aside = Vector3.Dot(direction, left);
            float above = Vector3.Dot(direction, up);
            float wanted = MathF.Atan2(aside, ahead);
            float letGo = look.Yaw + float.DegreesToRadians(LetGo);
            if (MathF.Abs(wanted) <= letGo)
            {
                float flat = MathF.Sqrt((ahead * ahead) + (aside * aside));
                yaw = Math.Clamp(wanted, -look.Yaw, look.Yaw);
                pitch = Math.Clamp(MathF.Atan2(above, flat), -look.Pitch, look.Pitch);
                amount = Math.Clamp(target.Weight, 0, 1);
            }
        }

        if (memory[StartedSlot] < 0.5f || Smoothing <= 0)
        {
            memory[YawSlot] = yaw;
            memory[PitchSlot] = pitch;
            memory[AmountSlot] = amount;
            memory[StartedSlot] = 1;
            return;
        }

        float share = 1 - MathF.Exp(-MathF.Abs(context.DeltaTime) / Smoothing);
        memory[YawSlot] += (yaw - memory[YawSlot]) * share;
        memory[PitchSlot] += (pitch - memory[PitchSlot]) * share;
        memory[AmountSlot] += (amount - memory[AmountSlot]) * share;
    }

    private static void AimEyes(RigLook look, ModelPose model, ReadOnlySpan<JointTransform> rest, Vector3 target, float amount)
    {
        foreach (int eye in look.Eyes)
        {
            Quaternion fromRest = model.GetRotation(eye) * Quaternion.Conjugate(rest[eye].Rotation);
            Vector3 forward = Vector3.Transform(Vector3.UnitZ, fromRest);
            Vector3 wanted = target - model.GetPosition(eye);
            Quaternion turn = LimbSolver.FromTo(forward, wanted);
            Quaternion share = Quaternion.Slerp(Quaternion.Identity, turn, amount);
            model.Rotate(eye, share);
        }
    }

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        base.Report(context, report);
        if (!Changed(context))
        {
            return;
        }

        Span<float> memory = context.Memory;
        string yaw = ReportText.Degrees(memory[YawSlot] * memory[AmountSlot]);
        report.Summary = $"yaw {yaw}";
        report.Add("Yaw", yaw);
        report.Add("Pitch", ReportText.Degrees(memory[PitchSlot] * memory[AmountSlot]));
        report.Add("Target", Target);
    }
}
