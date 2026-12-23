using System.Numerics;

namespace Straylight.Framework.Debugging;

/// <summary>A line of <see cref="DebugLines"/>, in the world, its colour as 0xAABBGGRR.</summary>
public readonly struct DebugLine
{
    public readonly Vector3 From;
    public readonly Vector3 To;
    public readonly uint Color;

    public DebugLine(Vector3 from, Vector3 to, uint color)
    {
        From = from;
        To = to;
        Color = color;
    }
}
