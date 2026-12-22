using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Debug;

/// <summary>The push constants of Overlay.hlsl: the texture's bindless index, whether the target stores linear values, the texture's place, its pixels to one of the target's, and whether it stores sRGB.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct OverlayConstants
{
    public uint Texture;
    public uint LinearOutput;
    public int OffsetX;
    public int OffsetY;
    public Vector2 Scale;
    public uint SrgbTexture;

    public OverlayConstants(uint texture, uint linearOutput, int offsetX, int offsetY, Vector2 scale, uint srgbTexture)
    {
        Texture = texture;
        LinearOutput = linearOutput;
        OffsetX = offsetX;
        OffsetY = offsetY;
        Scale = scale;
        SrgbTexture = srgbTexture;
    }
}
