namespace Straylight.Framework.Elements.Texts;

/// <summary>A letter of a text: its outline, and where it stands as if the text were one long line.</summary>
internal struct GlyphPlace
{
    public int Outline;
    public float X;
    public float Advance;
    public GlyphBreaks Breaks;
}
