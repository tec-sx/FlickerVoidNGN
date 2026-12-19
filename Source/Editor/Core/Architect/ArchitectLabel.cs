using System.Numerics;

using Straylight.Editor.Core.Buildings;

namespace Straylight.Editor.Core.Architect;

/// <summary>A label over the building in the viewport: where in the world, its words and how it looks.</summary>
public struct ArchitectLabel
{
    public Vector3 Point;
    public string Title;
    public string Detail;
    public PlanLabelKind Kind;

    public ArchitectLabel(Vector3 point, string title, string detail, PlanLabelKind kind)
    {
        Point = point;
        Title = title;
        Detail = detail;
        Kind = kind;
    }
}
