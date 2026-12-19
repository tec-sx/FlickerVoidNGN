using Straylight.Framework.Entities;

namespace Straylight.Extensions.Gameplay.Architect.Plans;

/// <summary>
/// A hole through a wall: its wall, how far its middle is from the wall's start, its width and height, where it holds in the wall's
/// height (<see cref="Anchor"/>, with a <see cref="Lift"/> from the floor when free), its four corners (top left, top right, bottom
/// right, bottom left, seen from the wall's left) and the fitting that owns it, if any: a door or window that cut it and gives its
/// size and corners.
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
    public EntityId Fitting;

    public PlanOpening(int id, int wall, float along)
    {
        Id = id;
        Wall = wall;
        Along = along;
    }
}
