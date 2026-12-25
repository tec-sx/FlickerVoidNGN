namespace Straylight.Framework.Graphics;

/// <summary>What the last frame drew and what writing it cost; each view's renderer keeps its own counts of the GPU's work.</summary>
public struct GraphicsStatistics
{
    public int Looks;
    public int Lights;
    public int Volumes;
    public int Batches;
    public int Decals;
    public int Coats;

    /// <summary>Rows whose entity moved, written into their scenes.</summary>
    public int MovedRows;

    /// <summary>Poses lent to the skins, one a drawn animated look.</summary>
    public int Poses;

    /// <summary>The poses that changed since the frame before, which the renderer skins again.</summary>
    public int PosesChanged;

    /// <summary>Views drawn.</summary>
    public int Views;

    /// <summary>The time writing the rows took, and recording the views.</summary>
    public double WriteMilliseconds;
    public double DrawMilliseconds;
}
