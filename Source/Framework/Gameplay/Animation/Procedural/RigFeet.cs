using System;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>
/// The feet found on a skeleton: each leg's limb, the pelvis that lowers, what the feet do, and a four-legged character's forelegs
/// with the joint they hang from, which lowers for them as the pelvis does for the legs.
/// </summary>
public sealed class RigFeet
{
    public readonly RigLimb Left;

    public readonly RigLimb Right;

    public readonly int Pelvis;

    public readonly bool Lock;

    public readonly bool Align;

    public readonly bool LowersPelvis;

    public RigFeet(RigLimb left, RigLimb right, int pelvis, bool locks, bool align, bool lowersPelvis)
    {
        Left = left;
        Right = right;
        Pelvis = pelvis;
        Lock = locks;
        Align = align;
        LowersPelvis = lowersPelvis;
    }

    public RigLimb? FrontLeft;

    public RigLimb? FrontRight;

    /// <summary>The joint the forelegs hang from; -1 without forelegs.</summary>
    public int Chest = -1;

    /// <summary>How many feet stand on the ground: two, or four with forelegs.</summary>
    public int Count
    {
        get
        {
            return FrontLeft is null || FrontRight is null ? 2 : ProceduralInputs.MostFeet;
        }
    }

    /// <summary>The limb of a foot, by its index in <see cref="ProceduralInputs.Ground"/>.</summary>
    public RigLimb GetLeg(int foot)
    {
        switch (foot)
        {
            case ProceduralInputs.Left:
                return Left;
            case ProceduralInputs.Right:
                return Right;
            case ProceduralInputs.FrontLeft when FrontLeft is not null:
                return FrontLeft;
            case ProceduralInputs.FrontRight when FrontRight is not null:
                return FrontRight;
            default:
                throw new ArgumentOutOfRangeException(nameof(foot), foot, "The character has no such foot.");
        }
    }
}
