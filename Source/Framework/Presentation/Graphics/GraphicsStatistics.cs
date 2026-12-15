namespace Straylight.Framework.Presentation.Graphics;

/// <summary>What the last frame drew and what writing it cost; each view's renderer keeps its own counts of the GPU's work.</summary>
public struct GraphicsStatistics
{
    public int Looks;
    public int Lights;
    public int Volumes;
    public int Batches;

    /// <summary>Rows whose entity moved, written into their scenes.</summary>
    public int MovedRows;

    /// <summary>Poses reserved in the skins, one a drawn animated look.</summary>
    public int Poses;

    /// <summary>Poses whose joints were copied, as they changed or moved in the skins.</summary>
    public int PosesCopied;

    /// <summary>Views drawn.</summary>
    public int Views;

    /// <summary>The time writing the rows took, and recording the views.</summary>
    public double WriteMilliseconds;
    public double DrawMilliseconds;
}
