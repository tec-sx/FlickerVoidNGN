namespace Straylight.Extensions.Gameplay.Architect.Plans;

/// <summary>
/// A wall of a storey's plan, from one corner to another: whether it is on the outside (the floor is laid inside the outside walls),
/// and its own thickness and height, 0 for the building's thickness and the storey's height.
/// </summary>
public sealed class PlanWall
{
    public int Id;
    public int From;
    public int To;
    public bool Outside;
    public float Thickness;
    public float Height;

    public PlanWall(int id, int from, int to, bool outside)
    {
        Id = id;
        From = from;
        To = to;
        Outside = outside;
    }
}
