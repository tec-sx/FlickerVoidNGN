using System.Numerics;

namespace Straylight.Editor.Core.Landscape;

/// <summary>The brush over the ground as a tool is given it: where it is, its size and how hard it works, and what is held with it.</summary>
public struct LandscapeBrush
{
    /// <summary>The place on the ground under the pointer.</summary>
    public Vector3 Point;

    public Vector3 Normal;

    /// <summary>Metres, 0.25 to 256.</summary>
    public float Radius;

    /// <summary>0 to 1.</summary>
    public float Strength;

    /// <summary>The share of the radius it fades out over: 0 a hard edge, 1 soft from the middle.</summary>
    public float Falloff;

    /// <summary>The left button is held.</summary>
    public bool IsDown;

    /// <summary>False while the pointer is over no ground; the point and the normal are then the last there were.</summary>
    public bool IsOverGround;

    /// <summary>Ctrl is held: lower, erase, take away.</summary>
    public bool IsInverted;

    /// <summary>Shift is held: the terrain's brushes smooth, others may ignore it.</summary>
    public bool IsSmoothing;

    /// <summary>The frame's seconds, at most 0.1: a tool lays its strength times these, never its strength a frame.</summary>
    public float Seconds;
}
