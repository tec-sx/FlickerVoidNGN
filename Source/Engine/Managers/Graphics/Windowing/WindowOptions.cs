namespace Straylight.Engine.Managers.Graphics.Windowing;

/// <summary>The window to open.</summary>
public sealed class WindowOptions
{
    public string Title = "Straylight";
    public WindowSize Size = new WindowSize(1280, 720);
    public WindowMode Mode;

    /// <summary>False opens it hidden, as tests do; it still has a surface to draw into.</summary>
    public bool Visible = true;
}
