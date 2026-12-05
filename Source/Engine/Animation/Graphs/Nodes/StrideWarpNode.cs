using System.Numerics;

using FlickerVoid.Engine.Animation.Procedural;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Engine.Animation.Graphs.Nodes;

/// <summary>
/// Lengthens or shortens the stride of the character's feet along the way it moves, so a walk played slower or faster than it
/// was made keeps its feet planted: by the character's speed over the animation's, its root motion's or its authored speed's,
/// within limits; the pelvis comes down where the legs would not reach.
/// </summary>
public sealed class StrideWarpNode : ProceduralNode
{
    private const int SpeedPin = 2;

    /// <summary>The character's speed when the pin is not linked, in the skeleton's units a second.</summary>
    public float Speed { get; set; }

    /// <summary>The speed the animation was made at, in the skeleton's units a second; 0 measures its root motion.</summary>
    public float AuthoredSpeed { get; set; }

    public float MinRatio { get; set; } = 0.5f;

    public float MaxRatio { get; set; } = 2;

    protected override IReadOnlyList<GraphPin> Pins => [GraphPin.Pose("Pose"), GraphPin.Value("Weight", Weight), GraphPin.Value("Speed", Speed)];

    protected override void Modify(NodeContext context, CharacterRig rig, ModelPose model, float weight)
    {
        RigFeet? feet = rig.Feet;
        if (feet is null)
        {
            return;
        }

        float authored = AuthoredSpeed;
        float seconds = MathF.Abs(context.DeltaTime);
        if (authored <= 0 && seconds > 0)
        {
            authored = context.RootMotion.Translation.Length() / seconds;
        }

        if (authored <= 1e-4f)
        {
            return;
        }

        float speed = context.Value(SpeedPin);
        float ratio = Math.Clamp(speed / authored, MinRatio, MaxRatio);
        if (MathF.Abs(ratio - 1) < 1e-4f)
        {
            return;
        }

        Vector3 velocity = context.Inputs.Velocity;
        Vector3 flat = new(velocity.X, 0, velocity.Z);
        Vector3 way = flat.LengthSquared() > 1e-8f ? Vector3.Normalize(flat) : Vector3.UnitZ;
        Vector3 pelvis = model.GetPosition(feet.Pelvis);
        Span<Vector3> goals = stackalloc Vector3[2];
        goals[0] = Stretch(model, feet.Left, pelvis, way, ratio, weight);
        goals[1] = Stretch(model, feet.Right, pelvis, way, ratio, weight);
        float left = LimbReach.FindDrop(model, feet.Left, goals[0]);
        float right = LimbReach.FindDrop(model, feet.Right, goals[1]);
        float drop = MathF.Max(left, right);
        if (drop > 0)
        {
            Vector3 lowered = pelvis - (Vector3.UnitY * drop);
            model.SetPosition(feet.Pelvis, lowered);
        }

        ReadOnlySpan<JointTransform> rest = context.Body.Skeleton.ModelRestPose;
        LimbReach.Reach(model, feet.Left, goals[0], Quaternion.Identity, false, 1, rest);
        LimbReach.Reach(model, feet.Right, goals[1], Quaternion.Identity, false, 1, rest);
    }

    /// <summary>Where the leg's foot goes with its distance from the pelvis along the way scaled by the ratio, as far as the weight says.</summary>
    private static Vector3 Stretch(ModelPose model, RigLimb leg, Vector3 pelvis, Vector3 way, float ratio, float weight)
    {
        Vector3 foot = model.GetPosition(leg.End);
        float along = Vector3.Dot(foot - pelvis, way);
        Vector3 stretched = foot + (way * (along * (ratio - 1)));
        return Vector3.Lerp(foot, stretched, weight);
    }
}
