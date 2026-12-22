namespace Straylight.Extensions.Presentation.Architect.Plans;

/// <summary>
/// The door in an opening, as the old building creator had it: one leaf or two that meet in the middle, swinging on a hinge (left,
/// right or along the top) by up to <see cref="Angle"/> degrees or sliding (left, right or up), out of the wall's outer side or in, how
/// thick a leaf is and how much smaller than the hole (<see cref="Margin"/>), where its handle is (up from the foot, in from the free
/// edge), and the window in each leaf with its glass. The Architect makes the leaves from it, sized to the hole.
/// </summary>
public sealed class PlanDoor
{
    public const float Speed = 1.6f;
    public const float SlideSpeed = 1;

    public bool Double;
    public DoorMotionType Motion;
    public DoorHingeType Hinge = DoorHingeType.Right;
    public DoorSlideType Slide;
    public bool Outward = true;
    public float Angle = 90;
    public float Thickness = 0.05f;
    public float Margin = 0.02f;
    public float HandleHeight = 1;
    public float HandleInset = 0.1f;

    /// <summary>How wide the window in each leaf is; 0 has none.</summary>
    public float WindowWidth;
    public float WindowHeight = 0.5f;

    /// <summary>How high the window's lower edge is above the door's foot.</summary>
    public float WindowFrom = 1.2f;
    public bool Glass = true;

    /// <summary>Whether the door has two leaves: a double door that swings, or slides to the sides; a top hinge or a slide up has one.</summary>
    public bool HasTwoLeaves
    {
        get
        {
            if (!Double)
            {
                return false;
            }

            if (Motion == DoorMotionType.Swing)
            {
                return Hinge != DoorHingeType.Top;
            }

            return Slide != DoorSlideType.Up;
        }
    }

    public PlanDoor Copy()
    {
        PlanDoor copy = new PlanDoor();
        copy.Double = Double;
        copy.Motion = Motion;
        copy.Hinge = Hinge;
        copy.Slide = Slide;
        copy.Outward = Outward;
        copy.Angle = Angle;
        copy.Thickness = Thickness;
        copy.Margin = Margin;
        copy.HandleHeight = HandleHeight;
        copy.HandleInset = HandleInset;
        copy.WindowWidth = WindowWidth;
        copy.WindowHeight = WindowHeight;
        copy.WindowFrom = WindowFrom;
        copy.Glass = Glass;
        return copy;
    }
}
