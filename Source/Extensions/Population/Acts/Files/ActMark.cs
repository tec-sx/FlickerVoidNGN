using System.Numerics;

namespace Straylight.Extensions.Acts.Files;

/// <summary>Where a role stands, measured from the spot.</summary>
public struct ActMark
{
    /// <summary>Whether the version says where the role stands.</summary>
    public bool IsSet;

    /// <summary>Metres to the right of the spot (x) and ahead of it (y).</summary>
    public Vector2 At;

    /// <summary>Metres over the ground, for a thing that is carried.</summary>
    public float Height;

    /// <summary>Radians from the spot's way.</summary>
    public float Facing;

    /// <summary>Whether they stay where they are, seated or standing, facing as they do.</summary>
    public bool Stays;

    /// <summary>The limb that has to reach the meet <see cref="FitMeet"/> from the mark, which is moved nearer or further for it; empty leaves it.</summary>
    public string FitLimb;

    public int FitMeet;
}
