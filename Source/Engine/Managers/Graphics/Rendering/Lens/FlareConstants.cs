using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lens;

/// <summary>The push constants of Flare.hlsl, for one pass; each float3 starts a 16-byte row, as HLSL packs them.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct FlareConstants
{
    public Vector2 SourceTexel;
    public Vector2 DestinationSize;
    public uint Source;
    public uint Destination;
    public uint Sampler;
    public uint Ghosts;
    public uint GhostCount;
    public float Threshold;
    public float ThresholdRange;
    public float Intensity;
    public float ChromaShift;
    public float EdgeFade;
    public float HaloRadius;
    public float HaloWidth;
    public Vector3 CenterColor;
    public float HaloIntensity;
    public Vector3 EdgeColor;
    public float HaloChroma;
    public float Aspect;
}
