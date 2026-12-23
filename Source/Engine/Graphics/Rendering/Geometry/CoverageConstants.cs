using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>The push constants of CoverageResolve.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CoverageConstants
{
    public uint Scene;
    public uint Depth;
    public uint Coverage;
    public uint Output;
}
