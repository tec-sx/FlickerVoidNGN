namespace Straylight.Framework.Interface.UI;

/// <summary>What the interface's last frame cost and showed.</summary>
public struct UIStatistics
{
    /// <summary>Layers over the screen.</summary>
    public int Layers;

    /// <summary>Markers over things in the world.</summary>
    public int Markers;

    /// <summary>Markers moved this frame: a still one is not moved again.</summary>
    public int MarkersMoved;

    /// <summary>Stages made, shown or not.</summary>
    public int Stages;

    /// <summary>Stages a stage view on screen shows.</summary>
    public int StagesShown;

    /// <summary>XAML files saved and made again this frame.</summary>
    public int Reloaded;

    /// <summary>Frames since the start in which the views were drawn again on the GPU, as they looked different.</summary>
    public int Redrawn;

    /// <summary>Frames since the start in which the interface was laid over the main view.</summary>
    public int Drawn;

    /// <summary>The time on the CPU of the last drawing of the views, the pipelines it had to make included.</summary>
    public double DrawMilliseconds;

    /// <summary>Exceptions of commands, bindings and pages told since the program started: each is a mistake in a view's code.</summary>
    public int Errors;

    /// <summary>The update's time on the CPU: files made again, bindings, layout and animations.</summary>
    public double UpdateMilliseconds;
}
