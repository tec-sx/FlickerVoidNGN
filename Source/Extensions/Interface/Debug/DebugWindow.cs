using System.Numerics;

namespace Straylight.Extensions.Debug;

/// <summary>A panel of the debug page: listed under its menu on the page's bar, drawn with Dear ImGui while open.</summary>
public abstract class DebugWindow
{
    public readonly string Title;

    /// <summary>The menu of the page's bar it is listed under.</summary>
    public readonly string Menu;

    public bool IsOpen;

    /// <summary>Whether it shows though the page is hidden, while it is open.</summary>
    public bool IsUrgent;

    /// <summary>Whether it wants the mouse wherever that is, as one that has a thing picked does.</summary>
    public bool TakesMouse;

    /// <summary>The size it opens at the first time, in pixels of a screen 1080 high; zero is as large as what it shows.</summary>
    public Vector2 FirstSize = new Vector2(320, 440);

    /// <summary>Where it opens the first time, in pixels of a screen 1080 high; zero is where ImGui puts it, a negative one is from the right or the bottom.</summary>
    public Vector2 FirstPlace;

    protected DebugWindow(string title, string menu)
    {
        Title = title;
        Menu = menu;
    }

    /// <summary>Runs each frame, open or not and with the page hidden too, for one that comes up by itself.</summary>
    public virtual void Update()
    {
    }

    /// <summary>Draws its contents between ImGui's Begin and End of a window of its title.</summary>
    public abstract void Draw();
}
