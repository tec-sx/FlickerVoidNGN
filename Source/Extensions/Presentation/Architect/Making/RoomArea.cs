using System.Numerics;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// An area closed by walls: its points on the walls' centre lines counter-clockwise, an arc's points on them, and for the edge from
/// each point the wall it runs along and whether the outside is beyond it (no other closed area).
/// </summary>
public sealed class RoomArea
{
    public readonly Vector2[] Points;
    public readonly PlanWall[] Walls;
    public readonly bool[] Outer;

    public RoomArea(Vector2[] points, PlanWall[] walls, bool[] outer)
    {
        Points = points;
        Walls = walls;
        Outer = outer;
    }
}
