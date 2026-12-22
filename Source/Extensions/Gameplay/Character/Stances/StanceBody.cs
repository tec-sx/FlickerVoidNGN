using System;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Extensions.Gameplay.Character.Stances;

/// <summary>
/// What a stance reads of a character, in metres from its origin at rest: the length of the limb it reaches with from its first
/// solved joint, that joint's height, how far it is ahead and to the side (signed, the model's X), and how far its farthest joint is
/// ahead; a body without a limb has only its front.
/// </summary>
public readonly struct StanceBody
{
    public readonly float Limb;

    public readonly float ShoulderUp;

    public readonly float ShoulderAhead;

    public readonly float ShoulderAside;

    public readonly float Front;

    public StanceBody(float limb, float shoulderUp, float shoulderAhead, float shoulderAside, float front)
    {
        Limb = limb;
        ShoulderUp = shoulderUp;
        ShoulderAhead = shoulderAhead;
        ShoulderAside = shoulderAside;
        Front = front;
    }

    public bool HasLimb
    {
        get
        {
            return Limb > 0;
        }
    }

    /// <summary>The body drawn <paramref name="scale"/> times as large.</summary>
    public StanceBody Scaled(float scale)
    {
        return new StanceBody(Limb * scale, ShoulderUp * scale, ShoulderAhead * scale, ShoulderAside * scale, Front * scale);
    }

    /// <summary>
    /// The body of the rig's limb of the name, measured on the skeleton's rest pose drawn at <paramref name="scale"/>; only its front
    /// without a rig or a limb of the name.
    /// </summary>
    public static StanceBody Measure(ActorRig? rig, Skeleton skeleton, string limb, float scale)
    {
        ReadOnlySpan<JointTransform> rest = skeleton.ModelRestPose;
        float front = 0;
        foreach (JointTransform joint in rest)
        {
            front = MathF.Max(front, joint.Translation.Z * scale);
        }

        RigLimb? found = null;
        if (rig is null || !rig.Limbs.TryGetValue(limb, out found))
        {
            return new StanceBody(0, 0, 0, 0, front);
        }

        int first = found.Upper;
        int start = Array.IndexOf(found.Joints, first);
        float length = 0;
        for (int index = start + 1; index < found.Joints.Length; index++)
        {
            Vector3 above = rest[found.Joints[index - 1]].Translation;
            Vector3 below = rest[found.Joints[index]].Translation;
            length += Vector3.Distance(above, below);
        }

        Vector3 shoulder = rest[first].Translation * scale;
        return new StanceBody(length * scale, shoulder.Y, shoulder.Z, shoulder.X, front);
    }
}
