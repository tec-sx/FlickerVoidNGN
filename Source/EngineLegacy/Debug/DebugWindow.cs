using System.Numerics;

namespace FlickerVoid.EngineLegacy.Debug;

/// <summary>
/// A debug panel: a titled ImGui window listed in the main menu under its category, where it is opened and closed. Derive from it and
/// draw the contents in <see cref="Render"/> with Dear ImGui calls, then add it to <see cref="DebugUi.Windows"/>.
/// </summary>
public abstract class DebugWindow
{
    protected DebugWindow(string title, string category)
    {
        Title = title;
        Category = category;
    }

    /// <summary>Names the window; unique among windows, ignoring case.</summary>
    public string Title { get; }

    /// <summary>The main menu this window is listed under.</summary>
    public string Category { get; }

    public bool IsOpen { get; set; }

    /// <summary>The size the window opens at the first time it is shown, before the layout remembers it; zero fits its contents.</summary>
    public virtual Vector2 DefaultSize => Vector2.Zero;

    /// <summary>
    /// Where the window's top left corner opens the first time it is shown, before the layout remembers it, set by whoever lays the
    /// windows out; null lets Dear ImGui place it.
    /// </summary>
    public Vector2? DefaultPosition { get; set; }

    /// <summary>Draws the contents inside the window while it is open.</summary>
    public abstract void Render();

    /// <summary>Draws over the game each frame the debug interface shows, open or not, such as lines in the world; nothing by default.</summary>
    public virtual void DrawOverlay()
    {
    }
}
