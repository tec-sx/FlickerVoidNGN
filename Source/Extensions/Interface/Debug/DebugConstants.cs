using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>The push constants of Content/Debug.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DebugConstants
{
    public Vector2 Scale;
    public Vector2 Translate;
    public uint Vertices;
    public uint Texture;
    public uint Sampler;
    public uint LinearOutput;
}
