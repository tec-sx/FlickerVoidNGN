using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lens;

/// <summary>The push constants of Glare.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GlareConstants
{
    public uint Source;
    public uint Points;
    public uint Width;
    public uint Height;
    public float Threshold;
    public float Intensity;
    public float Length;
    public float StreakWidth;
    public float Angle;
    public float Aspect;
}
