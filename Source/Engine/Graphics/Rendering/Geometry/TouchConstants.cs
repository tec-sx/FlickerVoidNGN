using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>What Touch.hlsl is told for one step, 48 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct TouchConstants
{
    public Vector2 WindowMin;
    public Vector2 WindowMinBefore;
    public uint Touches;
    public uint Count;
    public uint Before;
    public uint Output;
    public float Seconds;
    public Vector3 Padding;
}
