using System.Numerics;

namespace FlickerVoid.Engine.Ui.Text;

/// <summary>
/// A glyph drawn into the atlas: the page texture it is on, its rectangle there as texture coordinates, its size in pixels, and
/// where its top left corner stands from the pen's position on the baseline, in pixels. An empty glyph, such as a space, has no size.
/// </summary>
public readonly record struct AtlasGlyph(uint Texture, Vector4 Uv, int Width, int Height, int Left, int Top)
{
    public bool IsEmpty => Width == 0 || Height == 0;
}
