using System.Numerics;

using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Upscaling;

/// <summary>
/// What one frame gives an upscaler: its lit colour (HDR, before exposure), depth (0 near, 1 far) and motion at the render size,
/// the output it fills, the jitter it was drawn with, the exposure its colour is graded with and whether to drop the frames
/// before. Motion is in render pixels, from each pixel to where its surface stood the frame before, without the jitter; the
/// jitter is how far the view was moved, in render pixels right and down, from -0.5 to 0.5.
/// </summary>
public struct UpscaleInputs
{
    public GpuTexture Color;
    public GpuTexture Depth;
    public GpuTexture Motion;
    public GpuTexture Output;
    public Vector2 Jitter;
    public float Exposure;
    public bool Reset;

    /// <summary>Whether <see cref="Guides"/> holds what an upscaler that denoises reads beside the frame, in the ShaderRead state.</summary>
    public bool HasGuides;
    public DenoiseGuides Guides;
}
