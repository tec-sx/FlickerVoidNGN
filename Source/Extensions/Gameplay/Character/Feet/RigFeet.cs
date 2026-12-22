using System;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Extensions.Gameplay.Character.Feet;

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

    /// <summary>The height of the floor the clips stand on, in the skeleton's space (<see cref="CharacterFeet.Floor"/>).</summary>
    public float Floor;

    /// <summary>How far from the viewpoint the feet stand, in metres; 0 at any distance (<see cref="CharacterFeet.Distance"/>).</summary>
    public float Distance;

    /// <summary>How many feet stand on the ground: two, or four with forelegs.</summary>
    public int Count
    {
        get
        {
            return FrontLeft is null || FrontRight is null ? 2 : FeetState.MostFeet;
        }
    }

    /// <summary>Lowers the pelvis by <paramref name="drop"/> (a negative height), and further, by the weight, where a leg would not reach its goal.</summary>
    public void LowerPelvis(ModelPose model, ReadOnlySpan<Vector3> goals, float drop, float weight)
    {
        LimbReach.Lower(model, Pelvis, Left, Right, goals[FeetState.Left], goals[FeetState.Right], drop, weight);
    }

    /// <summary>The limb of a foot, by its index in <see cref="FeetState.Ground"/>.</summary>
    public RigLimb GetLeg(int foot)
    {
        switch (foot)
        {
            case FeetState.Left:
                return Left;
            case FeetState.Right:
                return Right;
            case FeetState.FrontLeft when FrontLeft is not null:
                return FrontLeft;
            case FeetState.FrontRight when FrontRight is not null:
                return FrontRight;
            default:
                throw new ArgumentOutOfRangeException(nameof(foot), foot, "The character has no such foot.");
        }
    }
}
