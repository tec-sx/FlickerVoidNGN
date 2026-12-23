using System.Numerics;

namespace Straylight.Extensions.Acts.Files;

/// <summary>A point of the spot where hands meet, as high as suits the bodies there.</summary>
public sealed class ActMeet
{
    public string Name = string.Empty;

    /// <summary>Metres to the right of the spot (x) and ahead of it (y).</summary>
    public Vector2 At;

    /// <summary>Metres over the ground, added to the joint's when there is one.</summary>
    public float Height;

    /// <summary>The joint whose height at rest it takes, the middle of those of the roles <see cref="Of"/>; empty for none.</summary>
    public string Joint = string.Empty;

    /// <summary>The roles the joint is measured on, those there.</summary>
    public int[] Of = System.Array.Empty<int>();
}
