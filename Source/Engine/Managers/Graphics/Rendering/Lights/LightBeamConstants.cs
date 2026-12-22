using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>
/// The push constants of LightBeams.hlsl: the beams' light as a share of the sun's, how high above the base the lit air reaches,
/// the base's height, the frame's buffer, the half size texture the lit air is marched into and the HDR target.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LightBeamConstants
{
    public Vector3 Color;
    public float Height;
    public float Base;
    public uint Frame;
    public uint Shafts;
    public uint Output;
}
