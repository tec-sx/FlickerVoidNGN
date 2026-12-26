using System.Numerics;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Texts;

/// <summary>A text on the screen: its words, how they are written, and where that puts its letters.</summary>
internal struct TextRow
{
    /// <summary>The element that shows it.</summary>
    public int Node;

    public char[] Letters;
    public int LetterCount;

    /// <summary>How it is written, what its element leaves unsaid taken from around it.</summary>
    public WordStyle Style;
    public FontFace? Face;

    /// <summary>Its letters after each other, right as long as <see cref="IsShaped"/>.</summary>
    public GlyphPlace[] Glyphs;
    public int GlyphCount;

    /// <summary>Its lines, right for <see cref="Room"/>.</summary>
    public TextLine[] Lines;
    public int LineCount;

    /// <summary>The width the lines were broken for; NaN for none yet.</summary>
    public float Room;

    /// <summary>How wide it is with no line broken but where it says so.</summary>
    public float NaturalWidth;

    /// <summary>The widest line and all of them together.</summary>
    public Vector2 Size;

    public bool IsShaped;
}
