using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>The push constants of Outline.hlsl: the silhouettes' mask and how far the line reaches from them, in pixels.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct OutlineConstants
{
    public uint Mask;
    public uint Width;

    public OutlineConstants(uint mask, uint width)
    {
        Mask = mask;
        Width = width;
    }
}
