using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>The push constants of Post.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PostConstants
{
    public Grading Grade;
    public float Bloom;
    public float CanvasIntensity;
    public uint Scene;
    public uint BloomTexture;
    public uint Canvas;
    public uint ClampSampler;
    public float CanvasImageHeight;
    public Vector3 CanvasTint;
    public float CanvasPanRight;
    public float CanvasPanUp;
    public float VignetteIntensity;
    public float VignetteRadius;
    public float VignetteSoftness;
    public float VignetteRoundness;
    public float DirtAmount;
    public uint Dirt;
    public uint Flare;
    public Vector3 VignetteColor;
    public uint WrapSampler;
}
