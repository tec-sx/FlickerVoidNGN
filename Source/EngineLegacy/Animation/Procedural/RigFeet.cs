namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>
/// The feet found on a skeleton: each leg's limb, the pelvis that lowers, what the feet do, and a four-legged character's forelegs
/// with the joint they hang from, which lowers for them as the pelvis does for the legs.
/// </summary>
public sealed record RigFeet(RigLimb Left, RigLimb Right, int Pelvis, bool Lock, bool Align, bool LowersPelvis)
{
    public RigLimb? FrontLeft { get; init; }

    public RigLimb? FrontRight { get; init; }

    /// <summary>The joint the forelegs hang from; -1 without forelegs.</summary>
    public int Chest { get; init; } = -1;

    /// <summary>How many feet stand on the ground: two, or four with forelegs.</summary>
    public int Count => FrontLeft is null || FrontRight is null ? 2 : ProceduralInputs.MostFeet;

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
