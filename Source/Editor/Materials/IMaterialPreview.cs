using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Editor.Materials;

/// <summary>Renders a material on a preview shape.</summary>
public interface IMaterialPreview
{
    /// <summary>A square image of the material as the view shows it, as Rgba8 pixels, top row first; null when nothing can be drawn now.</summary>
    byte[]? Render(MaterialFile material, PreviewView view, int size);
}
