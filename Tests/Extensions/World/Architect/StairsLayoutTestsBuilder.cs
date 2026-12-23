using System.Numerics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Extensions.Architect.Tests;

/// <summary>A stair at the middle of the plan climbing along +Z over 3.2 m, and its layout.</summary>
public sealed class StairsLayoutTestsBuilder
{
    public PlanStairs Stairs { get; } = new PlanStairs(1, 0, 0);

    public StairsLayout Layout { get; } = new StairsLayout();

    public float Climb { get; set; } = 3.2f;

    public StairsLayoutTestsBuilder Of(StairsKindType kind)
    {
        Stairs.Kind = kind;
        return this;
    }

    public StairsLayout Build()
    {
        Layout.Lay(Stairs, Climb, 0.2f).Should().BeTrue(Layout.Problem);
        return Layout;
    }

    public float GetTreadArea(int tread)
    {
        return PlanGeometry.SignedArea(Layout.GetTread(tread)) / 2;
    }

    /// <summary>Whether the floor above is open at the point.</summary>
    public bool IsOpen(Vector2 point)
    {
        List<Vector2[]> hole = new List<Vector2[]>();
        Layout.GetHole(hole);
        for (int i = 0; i < hole.Count; i++)
        {
            if (PlanGeometry.Contains(hole[i], point))
            {
                return true;
            }
        }

        return false;
    }
}
