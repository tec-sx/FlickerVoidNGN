namespace Straylight.Extensions.Water.Wading;

/// <summary>A mover that knows water, and how it stands in it.</summary>
internal struct WadeRow
{
    /// <summary>The depth of water it floats in.</summary>
    public float FloatDepth;

    public bool Swims;
    public bool IsMet;
    public WadeStateType State;
    public float Depth;

    /// <summary>Metres waded since the last step was heard.</summary>
    public float Way;
}
