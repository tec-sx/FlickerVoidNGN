using System.Numerics;

namespace Straylight.Editor.Core.Buildings;

/// <summary>A plan label's tag over the viewport: where it points, how big it shows, and its kind.</summary>
public readonly struct PlanTag
{
    public PlanTag(Vector2 centre, Vector2 size, PlanLabelKind kind)
    {
        Centre = centre;
        Size = size;
        Kind = kind;
    }

    public Vector2 Centre { get; }

    public Vector2 Size { get; }

    public PlanLabelKind Kind { get; }
}
