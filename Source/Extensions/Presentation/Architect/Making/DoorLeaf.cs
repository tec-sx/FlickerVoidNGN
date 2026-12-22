using System.Numerics;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// A door's leaf as the Architect makes it, in the opening's space (X along the wall from the opening's middle, Y up from its foot, Z
/// to the wall's left, so the wall's outer side is -Z): its pivot (the hinge, or where a slide starts), the axis it turns about or
/// slides along so that a positive value opens it, how far it opens (radians, or metres for a slide), the box it fills across and up
/// the wall and how deep (<see cref="Near"/> to <see cref="Far"/> out of the wall's centre line), its handle, the foot of its free
/// edge, and the window in it, if any.
/// </summary>
public struct DoorLeaf
{
    public Vector3 Pivot;
    public Vector3 Axis;
    public bool Slides;
    public float Open;
    public float Low;
    public float High;
    public float Bottom;
    public float Top;
    public float Near;
    public float Far;
    public Vector3 Handle;
    public Vector3 Free;
    public bool HasWindow;
    public float WindowLow;
    public float WindowHigh;
    public float WindowBottom;
    public float WindowTop;
}
