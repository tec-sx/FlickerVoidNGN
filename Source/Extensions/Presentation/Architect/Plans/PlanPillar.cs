namespace Straylight.Extensions.Presentation.Architect.Plans;

/// <summary>A pillar standing on a storey's floor up to its height: its id, its middle across the floor, its width and whether it is round.</summary>
public sealed class PlanPillar
{
    public const float DefaultSize = 0.4f;
    public const float MinimumSize = 0.05f;

    public int Id;
    public float X;
    public float Z;
    public float Size = DefaultSize;
    public bool Round;

    public PlanPillar(int id, float x, float z)
    {
        Id = id;
        X = x;
        Z = z;
    }
}
