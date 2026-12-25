namespace Straylight.Editor.Assets.Models;

/// <summary>Draws a model as the import popup's preview shows it, playing its take on from one picture to the next.</summary>
public interface IModelPreview
{
    /// <summary>
    /// The model as the view asks, its take played on by <paramref name="seconds"/> (from the start when the model or the take
    /// changed), as Rgba8 pixels, top row first; null when nothing can be drawn now, such as while the game is played.
    /// </summary>
    byte[]? Render(ModelPreviewView view, float seconds, int width, int height);
}
