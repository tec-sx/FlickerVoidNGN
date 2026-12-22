namespace Straylight.Extensions.Presentation.Architect.Plans;

/// <summary>A corner of a storey's plan, where walls start and end: its id and its place across the floor.</summary>
public sealed class PlanCorner
{
    public int Id;
    public float X;
    public float Z;

    public PlanCorner(int id, float x, float z)
    {
        Id = id;
        X = x;
        Z = z;
    }
}
