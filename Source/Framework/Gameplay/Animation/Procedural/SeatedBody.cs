using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Animation.Procedural;

/// <summary>
/// How a body of any size sits, with no clip made for it: its hips on what it sits on, its back to what it leans on, its feet flat or
/// hanging, its hands on its knees or on what they hold. Its measure in metres is read once from its rig, and its limbs are reached by
/// the names character files give them. Whoever owns the seats keeps one for each who sits.
/// </summary>
public struct SeatedBody
{
    private const string LeftLeg = "Leg.Left";
    private const string RightLeg = "Leg.Right";
    private const string LeftArm = "Arm.Left";
    private const string RightArm = "Arm.Right";

    // Of a grown body, whose leg is so long: how far the hip joints are over what they sit on, and before what they lean on.
    private const float GrownLeg = 0.86f;
    private const float GrownMiddle = 0.9f;
    private const float Under = 0.09f;
    private const float Behind = 0.13f;

    // How far the hand's joint is from what the hand holds, and how far the shoulders and the top of the head are over the hips.
    private const float Palm = 0.07f;
    private const float Shoulders = 0.5f;
    private const float Head = 0.94f;

    // How far the brow is before the hips, how far up the back it turns as one slides down, and how upright one stays at the least.
    private const float Brow = 0.1f;
    private const float Slides = 0.4f;
    private const float Slumped = 0.7f;

    // The hip joints in its pose, and how far its skeleton's origin is over its feet.
    private int _leftHip;
    private int _rightHip;
    private float _origin;
    private float _scale;

    // Its size against a grown one's, and the height of the end of its leg over the ground it stands on.
    private float _size;
    private float _thigh;
    private float _calf;
    private float _ankle;
    private Quaternion _leftFoot;
    private Quaternion _rightFoot;

    // The hip joints' middle over its feet at rest, and half the way between them.
    private float _hips;
    private float _half;

    /// <summary>Whether it has legs to place; one without sits at its middle.</summary>
    public bool HasLegs { get; private set; }

    /// <summary>One whose rig is not read yet: its middle, so high over its feet or 0 when that is not known, is its hips.</summary>
    public static SeatedBody Of(float middle)
    {
        SeatedBody body = default(SeatedBody);
        if (!(middle > 0))
        {
            middle = GrownMiddle;
        }

        body._size = middle / GrownMiddle;
        body._hips = middle;
        return body;
    }

    /// <summary>
    /// Where the hips are over the feet, in the person's own space: as they were posed last, so a clip that sits by itself is met too.
    /// The rig is measured once it is there; <paramref name="origin"/> is how far the person's origin is over their feet.
    /// </summary>
    public Vector3 FindHips(AnimatorTable animators, Entity who, float scale, float origin)
    {
        Vector3 standing = new Vector3(0, _hips, 0);
        if (!animators.Has(who))
        {
            return standing;
        }

        ActorRig? rig = animators.GetRig(who);
        if (!HasLegs && (rig is null || !TryMeasure(rig, scale, origin)))
        {
            return standing;
        }

        ReadOnlySpan<JointTransform> pose = animators.GetModelPose(who);
        if (_leftHip >= pose.Length || _rightHip >= pose.Length || !animators.IsPosed(who))
        {
            return new Vector3(0, _hips, 0);
        }

        Vector3 middle = (pose[_leftHip].Translation + pose[_rightHip].Translation) * (0.5f * _scale);
        middle.Y += _origin;
        return middle;
    }

    /// <summary>
    /// Where the feet of the standing body go for its hips to come onto the seat, and how it is <paramref name="turned"/>:
    /// <paramref name="seat"/> is where the small of the back meets what it sits on, <paramref name="facing"/> the way it looks,
    /// <paramref name="lean"/> how far its back leans back, in radians. One whose head would come higher than <paramref name="room"/>
    /// over the seat, unless that is 0, slides down in it until it does not.
    /// </summary>
    public readonly Vector3 FindFeet(Vector3 seat, Quaternion facing, float lean, float room, Vector3 hips, out Quaternion turned)
    {
        Vector3 over = new Vector3(0, Under * _size, Behind * _size);
        float head = Head * _size;
        float brow = Brow * _size;
        room -= over.Y;
        if (room > -over.Y && (head * MathF.Cos(lean)) + (brow * MathF.Sin(lean)) > room)
        {
            float upright = Math.Clamp(room / MathF.Sqrt((head * head) + (brow * brow)), Slumped, 1);
            float slumped = MathF.Atan2(brow, head) + MathF.Acos(upright);
            over.Z += Slides * _size * (MathF.Sin(slumped) - MathF.Sin(lean));
            lean = slumped;
        }

        turned = facing * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -lean);
        Vector3 joints = seat + Vector3.Transform(over, facing);
        return joints - Vector3.Transform(hips, turned);
    }

    /// <summary>Has the feet stand on a floor at the height, or hang over it, and lays the hands on the knees.</summary>
    public readonly void SetLimbs(AnimatorTable animators, Entity who, Vector3 hips, Quaternion facing, float floor, float weight)
    {
        if (!HasLegs)
        {
            return;
        }

        // Nobody sits with both feet side by side: one is a little ahead, by who they are.
        float uneven = 0.04f * _size;
        if ((who.Index & 1) == 0)
        {
            uneven = -uneven;
        }

        float height = MathF.Max(hips.Y - floor - _ankle, 0.05f);
        SeatedLeg left = SeatedLeg.Find(_thigh, _calf, height, uneven);
        SeatedLeg right = SeatedLeg.Find(_thigh, _calf, height, -uneven);
        SetSide(animators, who, hips, facing, true, _half, in left, weight);
        SetSide(animators, who, hips, facing, false, -_half, in right, weight);
    }

    /// <summary>Has the feet rest at the two places, or as near before them as the legs reach, and lays the hands on the knees.</summary>
    public readonly void SetLimbs(AnimatorTable animators, Entity who, Vector3 hips, Quaternion facing, Vector3 leftSole, Vector3 rightSole, float weight)
    {
        if (!HasLegs)
        {
            return;
        }

        Quaternion back = Quaternion.Conjugate(facing);
        Vector3 left = Vector3.Transform(leftSole - hips, back);
        Vector3 right = Vector3.Transform(rightSole - hips, back);
        SeatedLeg one = SeatedLeg.To(_thigh, _calf, new Vector2(left.Z, left.Y + _ankle));
        SeatedLeg other = SeatedLeg.To(_thigh, _calf, new Vector2(right.Z, right.Y + _ankle));
        SetSide(animators, who, hips, facing, true, left.X, in one, weight);
        SetSide(animators, who, hips, facing, false, right.X, in other, weight);
    }

    /// <summary>Has a hand hold on to the place, with the arm it has.</summary>
    public readonly void SetHand(AnimatorTable animators, Entity who, Vector3 hips, Quaternion facing, bool isLeft, Vector3 place, float weight)
    {
        Vector3 up = new Vector3(0, Shoulders * _size, 0);
        Vector3 chest = hips + Vector3.Transform(up, facing);
        Vector3 way = Vector3.Normalize(chest - place);
        AnimationTarget target = AnimationTarget.At(place + (way * (Palm * _size)), weight);
        animators.SetTarget(who, isLeft ? LeftArm : RightArm, in target);
    }

    /// <summary>Lets the limbs go to where the animation has them.</summary>
    public static void Release(AnimatorTable animators, Entity who)
    {
        animators.ClearTarget(who, LeftLeg);
        animators.ClearTarget(who, RightLeg);
        animators.ClearTarget(who, LeftArm);
        animators.ClearTarget(who, RightArm);
    }

    private readonly void SetSide(AnimatorTable animators, Entity who, Vector3 hips, Quaternion facing, bool isLeft, float side, in SeatedLeg leg, float weight)
    {
        Quaternion rest = isLeft ? _leftFoot : _rightFoot;
        Vector3 down = new Vector3(side, leg.Foot.Y, leg.Foot.X);
        Vector3 ankle = hips + Vector3.Transform(down, facing);
        AnimationTarget foot = new AnimationTarget(ankle, facing * rest, true, weight);
        animators.SetTarget(who, isLeft ? LeftLeg : RightLeg, in foot);
        Vector2 over = (leg.Knee * 0.72f) + new Vector2(0, (Under + 0.02f) * _size);
        Vector3 up = new Vector3(side, over.Y, over.X);
        Vector3 knee = hips + Vector3.Transform(up, facing);
        AnimationTarget hand = AnimationTarget.At(knee, weight);
        animators.SetTarget(who, isLeft ? LeftArm : RightArm, in hand);
    }

    // False for a rig without both legs, or with legs that are no legs.
    private bool TryMeasure(ActorRig rig, float scale, float origin)
    {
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
        float thigh = Vector3.Distance(hip, knee) * scale;
        float calf = Vector3.Distance(knee, foot) * scale;
        if (thigh < 0.02f || calf < 0.02f)
        {
            return false;
        }

        HasLegs = true;
        _thigh = thigh;
        _calf = calf;
        _leftHip = left.Upper;
        _rightHip = right.Upper;
        _leftFoot = rest[left.End].Rotation;
        _rightFoot = rest[right.End].Rotation;
        _scale = scale;
        _origin = origin;
        _ankle = MathF.Max((foot.Y * scale) + origin, 0);
        _size = (thigh + calf) / GrownLeg;
        _hips = ((hip.Y + other.Y) * 0.5f * scale) + origin;
        _half = MathF.Abs(hip.X - other.X) * 0.5f * scale;
        return true;
    }
}
