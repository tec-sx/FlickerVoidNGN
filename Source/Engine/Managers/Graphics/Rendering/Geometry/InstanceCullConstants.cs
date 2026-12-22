using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// The push constants of Instancing.hlsl: the frame's buffer, the batch's copies, the visible list and the arguments the cull
/// writes, how many copies and parts there are, the frame's tally, the copies' scale range as two halves, and the sphere round the
/// mesh before a copy places it.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct InstanceCullConstants
{
    public uint Frame;
    public uint Copies;
    public uint Visible;
    public uint Arguments;
    public uint Count;
    public uint Parts;
    public uint Counted;
    public uint Scales;
    public Vector3 Center;
    public float Radius;
}
