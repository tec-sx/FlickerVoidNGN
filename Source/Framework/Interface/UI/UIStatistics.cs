namespace Straylight.Framework.UI;

/// <summary>What the interface's last frame cost and showed.</summary>
public struct UIStatistics
{
    /// <summary>Views on the screen, hidden ones too.</summary>
    public int Views;

    /// <summary>Markers over things in the world.</summary>
    public int Markers;

    /// <summary>Markers moved this frame: a still one is not moved again.</summary>
    public int MarkersMoved;

    /// <summary>Stages made, shown or not.</summary>
    public int Stages;

    /// <summary>Stages on the screen.</summary>
    public int StagesShown;

    /// <summary>Screens in the world, those of them brought up to date this frame, as they were seen, and those drawn again in the last.</summary>
    public int Screens;
    public int ScreensUpdated;
    public int ScreensDrawn;

    /// <summary>Views, styles and pictures saved and read again this frame.</summary>
    public int Reloaded;

    /// <summary>Frames since the start in which all of the views were drawn again on the GPU, as they looked different.</summary>
    public int Redrawn;

    /// <summary>Frames since the start in which the interface was laid over the main view.</summary>
    public int Drawn;

    /// <summary>The time on the CPU of the last drawing of the views.</summary>
    public double DrawMilliseconds;

    /// <summary>What is wrong with the views in use, and what their models threw: each is in the log once.</summary>
    public int Problems;

    /// <summary>The update's time on the CPU: files read again, bindings, layout, motions and painting.</summary>
    public double UpdateMilliseconds;
}
