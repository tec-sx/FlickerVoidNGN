using Straylight.Framework.Entities;

namespace Straylight.Extensions.Presentation.Architect.Plans;

/// <summary>
/// A hole through a wall: its wall, how far its middle is from the wall's start, its width and height, where it holds in the wall's
/// height (<see cref="Anchor"/>, with a <see cref="Lift"/> from the floor when free), its four corners (top left, top right, bottom
/// right, bottom left, seen from the wall's left), the frame round it, a pane of glass in it (a window), the door in it, and the
/// fitting that owns it, if any: a door or window template placed in it, which gave it its first look.
/// </summary>
public sealed class PlanOpening
{
    public const int CornerCount = 4;

    public int Id;
    public int Wall;
    public float Along;
    public float Width = 1;
    public float Height = 2.1f;
    public OpeningAnchorType Anchor;
    public float Lift;
    public readonly OpeningCorner[] Corners = new OpeningCorner[CornerCount];

    /// <summary>How wide the frame round it is; 0 has none.</summary>
    public float Frame;

    /// <summary>Whether it is a window rather than a doorway, with or without its glass; a door's opening is neither.</summary>
    public bool Window;

    /// <summary>Whether a pane of glass fills a window; a door's leaves have their own.</summary>
    public bool Glass;

    /// <summary>The door in it; null for a doorway or a window.</summary>
    public PlanDoor? Door;

    /// <summary>Whether its frame, glass and door are its own; an opening placed before they were has its fitting's.</summary>
    public bool HasLook;

    public EntityId Fitting;

    public PlanOpening(int id, int wall, float along)
    {
        Id = id;
        Wall = wall;
        Along = along;
    }

    /// <summary>Takes the other's size, anchor, corners, frame, glass and a copy of its door: a fitting's opening laid on a new one.</summary>
    public void CopyLook(PlanOpening other)
    {
        Width = other.Width;
        Height = other.Height;
        Anchor = other.Anchor;
        Lift = other.Lift;
        for (int i = 0; i < CornerCount; i++)
        {
            Corners[i] = other.Corners[i];
        }

        Frame = other.Frame;
        Window = other.Window;
        Glass = other.Glass;
        Door = null;
        if (other.Door is not null)
        {
            Door = other.Door.Copy();
        }

        HasLook = true;
    }
}
