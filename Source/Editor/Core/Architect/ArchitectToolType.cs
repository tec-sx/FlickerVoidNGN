namespace Straylight.Editor.Core.Architect;

/// <summary>
/// The Architect's tool in hand, in the old editor's order: picking and dragging, pushing walls, moving corners, splitting and bending
/// walls, drawing inside walls and rooms, standing pillars, cutting openings, placing fittings, drawing stairs, elevators and holes in the floor,
/// putting a roof on.
/// </summary>
public enum ArchitectToolType
{
    Select,
    PushWall,
    MoveCorner,
    SplitWall,
    Arc,
    Wall,
    Room,
    Pillar,
    Opening,
    Fitting,
    Stairs,
    Elevator,
    Hole,
    Roof,
}
