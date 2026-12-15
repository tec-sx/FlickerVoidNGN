namespace Straylight.Framework.Interface.UI;

/// <summary>What the interface's last frame cost and showed.</summary>
public struct UIStatistics
{
    /// <summary>Layers over the screen.</summary>
    public int Layers;

    /// <summary>XAML files saved and made again this frame.</summary>
    public int Reloaded;

    /// <summary>Frames since the start in which the views were drawn again on the GPU, as they looked different.</summary>
    public int Redrawn;

    /// <summary>Frames since the start in which the interface was laid over the main view.</summary>
    public int Drawn;

    /// <summary>The update's time on the CPU: files made again, bindings, layout and animations.</summary>
    public double UpdateMilliseconds;
}
