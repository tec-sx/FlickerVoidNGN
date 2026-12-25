using System.Numerics;

namespace Straylight.Editor.Core.Viewports;

/// <summary>The brush of a mode as a tool is given it: where it lies on what it works on, its size and how hard it works, and what is held with it.</summary>
public struct ToolBrush
{
    /// <summary>The place under the pointer.</summary>
    public Vector3 Point;

    public Vector3 Normal;

    /// <summary>Metres, within what its mode allows.</summary>
    public float Radius;

    /// <summary>0 to 1.</summary>
    public float Strength;

    /// <summary>The share of the radius it fades out over: 0 a hard edge, 1 soft from the middle.</summary>
    public float Falloff;

    /// <summary>The left button is held.</summary>
    public bool IsDown;

    /// <summary>False while the pointer is over nothing the mode works on; the point and the normal are then the last there were.</summary>
    public bool IsOnSurface;

    /// <summary>Ctrl is held: lower, erase, take away.</summary>
    public bool IsInverted;

    /// <summary>Shift is held: brushes smooth, other tools may ignore it.</summary>
    public bool IsSmoothing;

    /// <summary>The frame's seconds, at most 0.1: a tool lays its strength times these, never its strength a frame.</summary>
    public float Seconds;

    public ToolBrush(float radius, float strength, float falloff)
    {
        Normal = Vector3.UnitY;
        Radius = radius;
        Strength = strength;
        Falloff = falloff;
    }
}
