using System.Collections.Generic;

namespace Straylight.Extensions.Gameplay.Architect.Plans;

/// <summary>
/// A storey of a building: the height its floor stands at (<see cref="Level"/>), how high its walls are, whether it has a flat
/// ceiling, and its plan: corners, walls between them, openings in the walls and rooms.
/// </summary>
public sealed class PlanStorey
{
    public float Level;
    public float Height = 3;
    public bool Ceiling;
    public readonly List<PlanCorner> Corners = new List<PlanCorner>();
    public readonly List<PlanWall> Walls = new List<PlanWall>();
    public readonly List<PlanOpening> Openings = new List<PlanOpening>();
    public readonly List<PlanRoom> Rooms = new List<PlanRoom>();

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
}
