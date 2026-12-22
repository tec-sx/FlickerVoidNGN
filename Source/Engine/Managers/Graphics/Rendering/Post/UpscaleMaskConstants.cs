using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>The push constants of Upscale.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct UpscaleMaskConstants
{
    public uint Scene;
    public uint Output;
    public uint ClampSampler;
    public uint Padding;
    public Vector2 Jitter;
    public Vector2 RenderSize;
}
