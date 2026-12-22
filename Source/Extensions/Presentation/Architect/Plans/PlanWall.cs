namespace Straylight.Extensions.Presentation.Architect.Plans;

/// <summary>
/// A wall of a storey's plan, from one corner to another: whether it is on the outside (the floor is laid inside the outside walls),
/// its own thickness and height, 0 for the building's thickness and the storey's height, and its bend: how far its middle stands off
/// the straight line between its corners, to the left walking from start to end (0 is straight), made of so many straight pieces.
/// </summary>
public sealed class PlanWall
{
    public const int DefaultSegments = 10;
    public const int MinimumSegments = 2;
    public const int MaximumSegments = 48;

    public int Id;
    public int From;
    public int To;
    public bool Outside;
    public float Thickness;
    public float Height;
    public float Bulge;
    public int Segments = DefaultSegments;

    public PlanWall(int id, int from, int to, bool outside)
    {
        Id = id;
        From = from;
        To = to;
        Outside = outside;
    }

    /// <summary>Whether the wall is bent into an arc.</summary>
    public bool IsArc
    {
        get { return Bulge > 1e-4f || Bulge < -1e-4f; }
    }
}
