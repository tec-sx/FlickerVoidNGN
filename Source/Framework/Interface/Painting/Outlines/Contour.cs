namespace Straylight.Framework.Painting.Outlines;

/// <summary>One line of an outline drawn without lifting the pen: where its curves lie, and whether it ends where it began.</summary>
public struct Contour
{
    public int First;
    public int Count;
    public bool IsClosed;
}
