using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>The push constants of the water's shaders.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WaterConstants
{
    public uint Frame;

    /// <summary>The surface drawn.</summary>
    public uint Row;

    /// <summary>The texture a compute shader writes.</summary>
    public uint Output;
}
