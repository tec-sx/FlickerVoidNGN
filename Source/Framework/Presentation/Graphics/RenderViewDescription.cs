namespace Straylight.Framework.Presentation.Graphics;

/// <summary>What a view is made with: the size of its picture, the layer it draws and whether it draws into a texture of its own.</summary>
public struct RenderViewDescription
{
    public int Width;
    public int Height;
    public int Layer;

    /// <summary>For the main view: draw into a texture of its own even when the game has a window.</summary>
    public bool OffScreen;

    public RenderViewDescription(int width, int height, int layer)
    {
        Width = width;
        Height = height;
        Layer = layer;
        OffScreen = false;
    }
}
