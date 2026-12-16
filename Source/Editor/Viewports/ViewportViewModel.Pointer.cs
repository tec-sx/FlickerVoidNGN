using System.Numerics;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>A left click without Alt, which the open mode takes.</summary>
    public void PointerPressed(Vector2 pixel, int width, int height)
    {
        Mode.PointerPressed(pixel, width, height);
    }

    /// <summary>A left click: Shift adds to the selection, Ctrl is kept for the kits' mesh tools.</summary>
    public void PointerPressed(Vector2 pixel, int width, int height, bool additive, bool loop)
    {
        Mode.PointerPressed(pixel, width, height);
    }

    /// <summary>A double click selects what is under the mouse; the kits' creators open what it places from here.</summary>
    public void DoubleClicked(Vector2 pixel, int width, int height, bool additive)
    {
        SelectAt(pixel, width, height);
    }

    /// <summary>Selects what is under the mouse in the scene: an icon first, then a mesh, or nothing; the game view has no icons.</summary>
    public void SelectAt(Vector2 pixel, int width, int height) => SceneMode.SelectAt(pixel, width, height);

    public void PointerMoved(Vector2 pixel, int width, int height)
    {
        Mode.PointerMoved(pixel, width, height);
    }

    public void PointerLeft()
    {
        Mode.PointerLeft();
    }

    public void PointerReleased() => Mode.PointerReleased();
}
