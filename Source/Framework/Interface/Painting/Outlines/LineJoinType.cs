namespace Straylight.Framework.Painting.Outlines;

/// <summary>How a stroke goes round a corner of its line.</summary>
public enum LineJoinType : byte
{
    /// <summary>The edges run on to a point, or are cut off where it would lie further out than four half widths.</summary>
    Sharp,
    Round,

    /// <summary>The corner is cut off.</summary>
    Cut,
}
