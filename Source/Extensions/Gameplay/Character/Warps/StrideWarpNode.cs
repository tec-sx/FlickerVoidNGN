using System;
using System.Collections.Generic;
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
/// Lengthens or shortens the stride of the character's feet along the way it moves, so a walk played slower or faster than it
/// was made keeps its feet planted: by the character's speed over the animation's, its root motion's or its authored speed's,
/// within limits; the pelvis comes down where the legs would not reach.
/// </summary>
public sealed class StrideWarpNode : ProceduralNode
{
    private const int SpeedPin = 2;
    private const int RatioSlot = 0;

    private readonly CharacterTrait _trait;

    /// <summary>A node reading what <paramref name="trait"/> found and keeps.</summary>
    public StrideWarpNode(CharacterTrait trait)
    {
        _trait = trait;
    }

    /// <summary>The character's speed when the pin is not linked, in the skeleton's units a second.</summary>
    public float Speed;

    /// <summary>The speed the animation was made at, in the skeleton's units a second; 0 measures its root motion.</summary>
    public float AuthoredSpeed;

    public float MinRatio = 0.5f;

    public float MaxRatio = 2;

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return new GraphPin[] { GraphPin.Pose("Pose"), GraphPin.Value("Weight", Weight), GraphPin.Value("Speed", Speed) };
        }
    }

    protected override int MemorySize
    {
        get
        {
            return 1;
        }
    }

    protected override void Modify(NodeContext context, ActorRig rig, ModelPose model, float weight)
    {
        context.Memory[RatioSlot] = 1;
        RigFeet? feet = FindLegs(rig);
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
        context.Memory[RatioSlot] = ratio;
        if (MathF.Abs(ratio - 1) < 1e-4f)
        {
            return;
        }

        Vector3 velocity = context.Inputs.Velocity;
        Vector3 flat = new Vector3(velocity.X, 0, velocity.Z);
        Vector3 way = flat.LengthSquared() > 1e-8f ? Vector3.Normalize(flat) : Vector3.UnitZ;
        Vector3 pelvis = model.GetPosition(feet.Pelvis);
        Span<Vector3> goals = stackalloc Vector3[2];
        goals[0] = Stretch(model, feet.Left, pelvis, way, ratio, weight);
        goals[1] = Stretch(model, feet.Right, pelvis, way, ratio, weight);
        feet.LowerPelvis(model, goals, 0, 1);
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
        Speed = reader.ReadFloat(data, "speed", Speed);
        AuthoredSpeed = reader.ReadFloat(data, "authoredSpeed", AuthoredSpeed);
        MinRatio = reader.ReadFloat(data, "minRatio", MinRatio, 0, 100);
        MaxRatio = reader.ReadFloat(data, "maxRatio", MaxRatio, 0, 100);
    }
}
