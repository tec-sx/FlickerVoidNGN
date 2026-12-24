namespace Straylight.Framework.Elements.Texts;

/// <summary>A line of a text: its letters, how wide they are, and whether it was cut short and ends in three dots.</summary>
internal struct TextLine
{
    public int Start;
    public int Count;
    public float Width;
    public bool IsCut;
}
