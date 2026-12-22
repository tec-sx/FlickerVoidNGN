using System.Collections.Generic;

namespace Straylight.Extensions.Presentation.Architect.Plans;

/// <summary>
/// A storey of a building: the height its floor stands at (<see cref="Level"/>), how high its walls are, whether it has a flat
/// ceiling, and its plan: corners, walls between them, openings in the walls, rooms, pillars, and whether a pillar stands at every
/// outside corner (<see cref="CornerPillars"/>, square, of <see cref="CornerPillarSize"/>).
/// </summary>
public sealed class PlanStorey
{
    public const float DefaultCornerPillarSize = 0.5f;

    public float Level;
    public float Height = 3;
    public bool Ceiling;
    public bool CornerPillars;
    public float CornerPillarSize = DefaultCornerPillarSize;
    public readonly List<PlanCorner> Corners = new List<PlanCorner>();
    public readonly List<PlanWall> Walls = new List<PlanWall>();
    public readonly List<PlanOpening> Openings = new List<PlanOpening>();
    public readonly List<PlanRoom> Rooms = new List<PlanRoom>();
    public readonly List<PlanPillar> Pillars = new List<PlanPillar>();

    public PlanCorner? FindCorner(int id)
    {
        for (int i = 0; i < Corners.Count; i++)
        {
            if (Corners[i].Id == id)
            {
                return Corners[i];
            }
        }

        return null;
    }

    public PlanWall? FindWall(int id)
    {
        for (int i = 0; i < Walls.Count; i++)
        {
            if (Walls[i].Id == id)
            {
                return Walls[i];
            }
        }

        return null;
    }

    public PlanOpening? FindOpening(int id)
    {
        for (int i = 0; i < Openings.Count; i++)
        {
            if (Openings[i].Id == id)
            {
                return Openings[i];
            }
        }

        return null;
    }

    public PlanPillar? FindPillar(int id)
    {
        for (int i = 0; i < Pillars.Count; i++)
        {
            if (Pillars[i].Id == id)
            {
                return Pillars[i];
            }
        }

        return null;
    }
}
