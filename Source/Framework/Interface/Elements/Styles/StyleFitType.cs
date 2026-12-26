namespace Straylight.Framework.Elements.Styles;

/// <summary>How a picture is fitted into a box of another form.</summary>
public enum StyleFitType : byte
{
    /// <summary>All of it shows, in the middle, with room left at two sides.</summary>
    Whole,

    /// <summary>It covers the box, and what is over at two sides is cut off.</summary>
    Cover,

    /// <summary>It is pulled into the box's form.</summary>
    Stretch,
}
