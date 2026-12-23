using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Animation.Skeletons;

namespace Straylight.Extensions.Props.Seats;

/// <summary>What a seat asks of a body, in metres: where its hips are and how long its legs, read once from its rig.</summary>
internal struct SeatedBody
{
    /// <summary>The limbs' names, as character files give them.</summary>
    public const string LeftLeg = "Leg.Left";
    public const string RightLeg = "Leg.Right";

    // Of a grown body's leg of 0.86 m: how far the hip joints are over what they sit on, and before what they lean on.
    private const float GrownLeg = 0.86f;
    private const float Under = 0.09f;
    private const float Behind = 0.13f;

    /// <summary>Whether it has legs to place; one without sits at its middle.</summary>
    public bool HasLegs;

    /// <summary>The hip joints in its pose, and how far its skeleton's origin is over its feet.</summary>
    public int LeftHip;
    public int RightHip;
    public float Origin;
    public float Scale;

    /// <summary>Its size against a grown one's.</summary>
    public float Size;
    public float Thigh;
    public float Calf;

    /// <summary>The height of the end of its leg over the ground it stands on.</summary>
    public float Ankle;
    public Quaternion LeftFoot;
    public Quaternion RightFoot;

    /// <summary>The hip joints' middle over its feet at rest, and half the way between them.</summary>
    public float Hips;
    public float Half;

    public readonly float Seat
    {
        get
        {
            return Under * Size;
        }
    }

    public readonly float Back
    {
        get
        {
            return Behind * Size;
        }
    }

    /// <summary>One without a rig: its middle is its hips.</summary>
    public static SeatedBody Of(float middle)
    {
        SeatedBody body = default(SeatedBody);
        body.Size = middle / 0.9f;
        body.Hips = middle;
        return body;
    }

    /// <summary>False for a rig without both legs, or with legs that are no legs.</summary>
    public static bool TryMeasure(ActorRig rig, float scale, float origin, out SeatedBody body)
    {
        body = default(SeatedBody);
        IReadOnlyDictionary<string, RigLimb> limbs = rig.Limbs;
        RigLimb? left;
        RigLimb? right;
        if (!limbs.TryGetValue(LeftLeg, out left) || !limbs.TryGetValue(RightLeg, out right))
        {
            return false;
        }

        ReadOnlySpan<JointTransform> rest = rig.Body.Skeleton.ModelRestPose;
        Vector3 hip = rest[left.Upper].Translation;
        Vector3 knee = rest[left.Lower].Translation;
        Vector3 foot = rest[left.End].Translation;
        Vector3 other = rest[right.Upper].Translation;
        body.Thigh = Vector3.Distance(hip, knee) * scale;
        body.Calf = Vector3.Distance(knee, foot) * scale;
        if (body.Thigh < 0.02f || body.Calf < 0.02f)
        {
            return false;
        }

        body.HasLegs = true;
        body.LeftHip = left.Upper;
        body.RightHip = right.Upper;
        body.LeftFoot = rest[left.End].Rotation;
        body.RightFoot = rest[right.End].Rotation;
        body.Scale = scale;
        body.Origin = origin;
        body.Ankle = MathF.Max((foot.Y * scale) + origin, 0);
        body.Size = (body.Thigh + body.Calf) / GrownLeg;
        body.Hips = ((hip.Y + other.Y) * 0.5f * scale) + origin;
        body.Half = MathF.Abs(hip.X - other.X) * 0.5f * scale;
        return true;
    }
}
