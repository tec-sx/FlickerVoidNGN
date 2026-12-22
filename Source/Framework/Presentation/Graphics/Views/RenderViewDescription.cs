namespace Straylight.Framework.Presentation.Graphics.Views;

/// <summary>
/// What a view is made with: the size of its picture, the layer it draws, whether it draws into a texture of its own and whether
/// that texture keeps the picture as a screen shows it.
/// </summary>
public struct RenderViewDescription
{
    public int Width;
    public int Height;
    public int Layer;

    /// <summary>For the main view: draw into a texture of its own even when the game has a window.</summary>
    public bool OffScreen;

    /// <summary>
    /// Whether its texture keeps the picture encoded as sRGB, the bytes a screen shows, for an editor that copies them to its own
    /// window; otherwise it keeps linear values, for a pass or an interface that samples it.
    /// </summary>
    public bool Srgb;

    public RenderViewDescription(int width, int height, int layer)
    {
        Width = width;
        Height = height;
        Layer = layer;
        OffScreen = false;
        Srgb = false;
    }
}
