namespace Straylight.Editor.Core.Architect;

/// <summary>
/// What a held button drags in the Architect: nothing, a wall pushed, a corner moved, an opening slid, a wall's height, a door's handle,
/// a wall's arc, a room's rectangle, a pillar, stairs or an elevator drawn, moved or turned, a roof's pitch, or a hole's rectangle.
/// </summary>
public enum ArchitectDragType
{
    None,
    Push,
    Corner,
    Slide,
    Height,
    Handle,
    Arc,
    Rectangle,
    Pillar,
    DrawStairs,
    MoveStairs,
    TurnStairs,
    DrawElevator,
    MoveElevator,
    TurnElevator,
    Pitch,
    Hole,
}
