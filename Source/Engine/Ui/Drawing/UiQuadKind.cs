namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>What a quad draws; the values are the shader's.</summary>
public enum UiQuadKind : byte
{
    None = 0,
    Box = 1,
    Ellipse = 2,
    Polygon = 3,
    Line = 4,
    Glyph = 5,
    Image = 6,
}
