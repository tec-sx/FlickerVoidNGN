namespace Straylight.Framework.Painting.Outlines;

/// <summary>How a line is drawn along an outline: its width in the outline's own units, its ends and its corners.</summary>
public struct Stroke
{
    public float Width;
    public LineEndType Ends;
    public LineJoinType Joins;

    public Stroke(float width, LineEndType ends, LineJoinType joins)
    {
        Width = width;
        Ends = ends;
        Joins = joins;
    }
}
