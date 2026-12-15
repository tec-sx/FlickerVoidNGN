namespace Straylight.Framework.Interface.UI;

/// <summary>What the interface's last frame cost and showed.</summary>
public struct UIStatistics
{
    /// <summary>Layers over the screen.</summary>
    public int Layers;

    /// <summary>XAML files saved and made again this frame.</summary>
    public int Reloaded;

    /// <summary>The update's time on the CPU: files made again, bindings, layout and animations.</summary>
    public double UpdateMilliseconds;
}
