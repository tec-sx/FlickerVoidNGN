using System;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Playables;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// Bends the actor toward the game's targets in the warp windows open this frame, from the clips playing and the timelines:
/// a window on the root moves the actor so the clip's remaining root motion ends on the target when the window closes; a
/// window on a joint brings the limb ending there to the target, all the way by the window's end.
/// </summary>
public sealed class WarpNode : ProceduralNode
{
    protected internal override void Update(NodeContext context)
    {
        context.Read(PosePin);
        float weight = Math.Clamp(context.Value(WeightPin), 0, 1);
        if (weight <= 0)
        {
            return;
        }

        foreach (OpenWarp warp in context.Warps)
        {
            RigTarget target;
            if (warp.Joint.Length == 0 && context.Inputs.TryGetTarget(warp.Target, out target))
            {
                WarpRoot(context, warp, target, weight * Math.Clamp(target.Weight, 0, 1));
            }
        }
    }

    protected override void Modify(NodeContext context, ActorRig rig, ModelPose model, float weight)
    {
        Skeleton skeleton = context.Body.Skeleton;
        foreach (OpenWarp warp in context.Warps)
        {
            RigTarget target;
            if (warp.Joint.Length == 0 || !context.Inputs.TryGetTarget(warp.Target, out target))
            {
                continue;
            }

            int joint = skeleton.Find(warp.Joint);
            RigLimb? limb = FindLimb(rig, joint);
            if (limb is null)
            {
                continue;
            }

            float ramp = 1;
            if (warp.Length > 0)
            {
                ramp = Math.Clamp(1 - (warp.Remaining / warp.Length), 0, 1);
            }

            float reach = ramp * weight * Math.Clamp(target.Weight, 0, 1);
            WarpJoint(model, limb, warp.Channels, target, reach, skeleton.ModelRestPose);
        }
    }

    /// <summary>Moves this frame's root motion so the actor, moved on by the clip's remaining motion, ends on the target.</summary>
    private static void WarpRoot(NodeContext context, in OpenWarp warp, in RigTarget target, float weight)
    {
        float seconds = MathF.Abs(context.DeltaTime);
        float left = warp.Remaining + seconds;
        if (left <= 0)
        {
            return;
        }

        float share = Math.Clamp(seconds / left, 0, 1) * weight;
        JointTransform motion = context.RootMotion;
        Vector3 translation = motion.Translation;
        Quaternion rotation = motion.Rotation;
        if (warp.Channels != WarpChannels.Rotation)
        {
            Vector3 still = Vector3.Transform(warp.Motion.Translation, rotation);
            Vector3 missing = target.Position - (translation + still);
            translation += missing * share;
        }

        if (warp.Channels != WarpChannels.Position && target.HasRotation)
        {
            Quaternion ends = rotation * warp.Motion.Rotation;
            Quaternion missing = target.Rotation * Quaternion.Conjugate(ends);
            Quaternion turn = Quaternion.Slerp(Quaternion.Identity, missing, share);
            rotation = Quaternion.Normalize(turn * rotation);
        }

        context.RootMotion = new JointTransform(rotation, translation, motion.Scale);
    }

    private static void WarpJoint(ModelPose model, RigLimb limb, WarpChannels channels, in RigTarget target, float reach, ReadOnlySpan<JointTransform> rest)
    {
        if (reach <= 0)
        {
            return;
        }

        bool turns = target.HasRotation && channels != WarpChannels.Position;
        if (channels != WarpChannels.Rotation)
        {
            LimbReach.Reach(model, limb, target.Position, target.Rotation, turns, reach, rest);
            return;
        }

        if (turns)
        {
            Quaternion now = model.GetRotation(limb.End);
            Quaternion turned = Quaternion.Slerp(now, target.Rotation, reach);
            model.SetRotation(limb.End, turned);
        }
    }

    private static RigLimb? FindLimb(ActorRig rig, int joint)
    {
        if (joint < 0)
        {
            return null;
        }

        foreach (RigLimb limb in rig.Limbs.Values)
        {
            if (limb.End == joint)
            {
                return limb;
            }
        }

        return null;
    }
}
