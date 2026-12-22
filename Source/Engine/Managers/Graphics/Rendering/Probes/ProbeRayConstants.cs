using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Probes;

/// <summary>
/// The push constants of ProbeRays.hlsl: the frame buffer, the rays' buffer, the probes' buffer, how many rays each probe traces,
/// the frame's number, which turns its rays, and how much of the probes' history the update keeps.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ProbeRayConstants
{
    public uint Frame;
    public uint Rays;
    public uint Probes;
    public uint RayCount;
    public uint Number;
    public float Hysteresis;
}
