namespace Straylight.Extensions.Water.Floats;

/// <summary>A body that floats and how it lay in the water last.</summary>
internal struct FloatRow
{
    public FloatDescription Description;
    public bool IsOwned;

    /// <summary>The surface's height it was last held to, against which a level that moves under a sleeper is seen.</summary>
    public float Surface;

    /// <summary>How much of it is under, 0 to 1.</summary>
    public float Submerged;
}
