using System.Collections.Generic;

namespace Straylight.Extensions.Presentation.Architect.Plans;

/// <summary>
/// A building as its scene row keeps it: the walls' and floors' thickness, the parts' material and its storeys, each a plan. It is all that is saved; the
/// parts are made from it. Pattern: the plan is the model, the parts a view of it.
/// </summary>
public sealed class BuildingPlan
{
    public float Wall = 0.3f;
    public float Floor = 0.2f;

    /// <summary>The material every part is drawn with; empty for the default.</summary>
    public string Material = string.Empty;
    public readonly List<PlanStorey> Storeys = new List<PlanStorey>();

    /// <summary>A wall's thickness: its own, or the building's.</summary>
    public float GetThickness(PlanWall wall)
    {
        if (wall.Thickness > 0)
        {
            return wall.Thickness;
        }

        return Wall;
    }

    /// <summary>A wall's height above its storey's floor: its own, or the storey's.</summary>
    public static float GetHeight(PlanStorey storey, PlanWall wall)
    {
        if (wall.Height > 0)
        {
            return wall.Height;
        }

        return storey.Height;
    }
}
