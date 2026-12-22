namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>
/// A shadow-casting lamp of the frame, as the light gather pass hands out shadows: which lamp it is (its kind and row), its place
/// among the frame's lights, how far it is from the focus, how many pixels its ball is across, and what it was given.
/// </summary>
internal struct ShadowCaster
{
    public int Kind;
    public int Row;
    public int Light;
    public float Distance;
    public float Diameter;

    /// <summary>Its traced channel, from 1; 0 for none.</summary>
    public int Channel;

    /// <summary>The size of its atlas tiles; 0 for none.</summary>
    public int Size;
}
