namespace Straylight.Framework.Painting.Outlines;

/// <summary>How a stroke ends where its line does.</summary>
public enum LineEndType : byte
{
    /// <summary>Cut off at the end itself.</summary>
    Flat,

    /// <summary>A half circle past the end.</summary>
    Round,

    /// <summary>Cut off half a width past the end.</summary>
    Square,
}
