using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Painting;

/// <summary>What Paint.hlsl is told for a draw.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct PaintConstants
{
    public Vector2 Scale;
    public uint List;
    public uint Outlines;
    public uint Groups;
    public uint Clips;
    public uint Fills;
    public uint Warps;
    public float Seconds;
}
