namespace Straylight.Extensions.Foliage.Placing;

/// <summary>The one place a square of the lattice holds: where, how the plant there is turned and sized, and the density from which there is one.</summary>
internal struct LatticePlace
{
    public float X;
    public float Z;
    public float Threshold;
    public float Turn;

    /// <summary>From the least scale at 0 to the most at 1.</summary>
    public float Size;

    /// <summary>A number to pick the individual by.</summary>
    public int Pick;
}
