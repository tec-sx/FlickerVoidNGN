namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>Draws a model as the import popup's preview shows it, playing its take on from one picture to the next.</summary>
public interface IModelPreview
{
    /// <summary>
    /// The model as the view asks, its take played on by <paramref name="seconds"/> (from the start when the model or the take
    /// changed), as Rgba8 pixels, top row first.
    /// </summary>
    byte[] Render(ModelPreviewView view, float seconds, int width, int height);
}
