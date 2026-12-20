namespace Straylight.Editor.Core.Architect;

/// <summary>What a held button drags in the Architect: nothing, a wall pushed, a corner moved, an opening slid, a wall's height, or a door's handle.</summary>
public enum ArchitectDragType
{
    None,
    Push,
    Corner,
    Slide,
    Height,
    Handle,
}
