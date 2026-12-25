using System.Numerics;

namespace Straylight.Extensions.Debug;

/// <summary>A panel of the debug page: listed under its menu on the page's bar, drawn with Dear ImGui while open.</summary>
public abstract class DebugWindow
{
    public readonly string Title;

    /// <summary>The menu of the page's bar it is listed under.</summary>
    public readonly string Menu;

    public bool IsOpen;

    /// <summary>The size it opens at the first time, in pixels of a screen 1080 high; zero is as large as what it shows.</summary>
    public Vector2 FirstSize = new Vector2(320, 440);

    protected DebugWindow(string title, string menu)
    {
        Title = title;
        Menu = menu;
    }

    /// <summary>Draws its contents between ImGui's Begin and End of a window of its title.</summary>
    public abstract void Draw();
}
