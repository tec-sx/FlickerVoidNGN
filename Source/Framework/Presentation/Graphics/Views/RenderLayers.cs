namespace Straylight.Framework.Presentation.Graphics.Views;

/// <summary>
/// The layers looks, lights and volumes stand on. Each layer in use is a render scene of its own, so a view draws one layer and no
/// row is copied to draw it: the world on <see cref="World"/>, a menu's stage or an editor's helpers on another.
/// </summary>
public static class RenderLayers
{
    public const int World = 0;

    /// <summary>The layers there are, numbered from 0.</summary>
    public const int Count = 16;
}
