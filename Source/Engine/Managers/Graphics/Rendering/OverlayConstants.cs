using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>The push constants of Overlay.hlsl: the texture's bindless index, whether the target stores linear values, the texture's place and whether it stores sRGB.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct OverlayConstants
{
    public uint Texture;
    public uint LinearOutput;
    public int OffsetX;
    public int OffsetY;
    public uint SrgbTexture;

    public OverlayConstants(uint texture, uint linearOutput, int offsetX, int offsetY, uint srgbTexture)
    {
        Texture = texture;
        LinearOutput = linearOutput;
        OffsetX = offsetX;
        OffsetY = offsetY;
        SrgbTexture = srgbTexture;
    }
}
