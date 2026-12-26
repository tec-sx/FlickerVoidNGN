namespace Straylight.Framework.Elements.Styles;

/// <summary>How a width, a height, a column or a row is found.</summary>
public enum StyleSizeType : byte
{
    /// <summary>As wide as the room it is given, or as its content where it stands in a row, or is aligned.</summary>
    Auto,

    /// <summary>As its content.</summary>
    Fit,

    /// <summary>A share of what the others leave.</summary>
    Fill,

    /// <summary>A length.</summary>
    Number,

    /// <summary>A part of the room it is given.</summary>
    Percent,
}
