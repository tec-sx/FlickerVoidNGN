using Straylight.Extensions.Gameplay.Architect.Plans;

namespace Straylight.Extensions.Gameplay.Architect;

/// <summary>
/// What a fitting (a door or a window, a template of solids, a joint and tags) asks of the opening it cuts: its size, where it holds
/// in the wall's height when first placed, its corners, and whether it may be resized (the hole then keeps its own size and the
/// fitting is stretched to it).
/// </summary>
public sealed class FittingDescription
{
    public float Width = 1;
    public float Height = 2.1f;
    public OpeningAnchorType Anchor;
    public float Lift;
    public readonly OpeningCorner[] Corners = new OpeningCorner[PlanOpening.CornerCount];
    public bool Resize;
}
