namespace Straylight.Framework.Elements.Styles;

/// <summary>What a style can say of an element.</summary>
public enum StylePropertyType : byte
{
    None,

    // Where it lies and how large it is.
    Layout,
    Width,
    Height,
    Size,
    MinWidth,
    MaxWidth,
    MinHeight,
    MaxHeight,
    Margin,
    Padding,
    Gap,
    Align,
    Items,
    Justify,
    Columns,
    Rows,
    Column,
    Row,
    ColumnSpan,
    RowSpan,
    Visible,
    Hidden,

    // Where it is drawn, which moves nothing else.
    X,
    Y,
    Scale,
    Turn,
    Origin,

    // What it looks like.
    Opacity,
    Clip,
    Hits,
    Fill,
    Line,
    LineEnds,
    LineJoins,
    Corners,
    Glow,
    Sweep,
    Segments,
    Reveal,
    Glitch,
    Ripple,
    Fit,
    Transition,

    // What it says to every text and icon in it.
    Color,
    Font,
    FontSize,
    FontWeight,
    LetterSpacing,
    LineHeight,
    TextAlign,
    Underline,
    Strike,
    Wrap,
    Trim,

    Count,
}
