using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>The push constants of Lighting.hlsl: the frame buffer, the target, the fog volume's kernels' textures, the time and the flat look.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LightingConstants
{
    public uint Frame;
    public uint Output;
    public uint Lit;
    public uint History;
    public uint Integrated;
    public uint KeepsHistory;
    public uint Number;
    public uint Fog;
    public float Time;
    public uint Flat;

    public LightingConstants(uint frame, uint output, float time, bool flat)
    {
        Frame = frame;
        Output = output;
        Lit = GpuLight.None;
        History = GpuLight.None;
        Integrated = GpuLight.None;
        KeepsHistory = 0;
        Number = 0;
        Fog = GpuLight.None;
        Time = time;
        Flat = 0;
        if (flat)
        {
            Flat = 1;
        }
    }
}
