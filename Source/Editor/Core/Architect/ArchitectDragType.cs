namespace Straylight.Editor.Core.Architect;

/// <summary>What a held button drags in the Architect: nothing, a wall pushed, a corner moved, an opening slid, or a wall's height.</summary>
public enum ArchitectDragType
{
    None,
    Push,
    Corner,
    Slide,
    Height,
}
