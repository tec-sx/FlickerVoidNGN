namespace Straylight.Extensions.Architect.Plans;

/// <summary>What the building does to the ground under it: whether it is set level, how far beyond the walls, how it eases back, how far the floor stands over it, and the ground's layer painted there.</summary>
public sealed class PlanSite
{
    public const float DefaultMargin = 0.5f;
    public const float DefaultBank = 2;
    public const float DefaultStep = 0.2f;

    public bool Flatten;
    public float Margin = DefaultMargin;
    public float Bank = DefaultBank;
    public float Step = DefaultStep;
    public string Layer = string.Empty;
}
