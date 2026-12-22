using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Extensions.Presentation.Architect;

/// <summary>
/// What a fitting (a door or a window, a template with tags and its own decoration) gives the opening it is placed in: the opening's
/// size, anchor, corners, frame, glass and door, which the opening then keeps as its own, and whether the template's root is stretched
/// to the hole.
/// </summary>
public sealed class FittingDescription
{
    public readonly PlanOpening Opening = new PlanOpening(0, 0, 0);
    public bool Resize;
}
