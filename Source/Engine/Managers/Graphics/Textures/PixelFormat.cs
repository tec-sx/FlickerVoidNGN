namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>Texture and render target formats; the values are DXGI's.</summary>
public enum PixelFormat
{
    None = 0,
    Rgba32Float = 2,

    /// <summary>32-bit float depth and an 8-bit stencil, where a GPU has no 24-bit depth (AMD's).</summary>
    Depth32FloatStencil8 = 20,
    Rgba16Float = 10,
    Rg11B10Float = 26,
    Rgba8UNorm = 28,
    Rgba8UNormSrgb = 29,
    Rg16Float = 34,
    Depth32Float = 40,
    R32Float = 41,
    Depth24UNormStencil8 = 45,
    R16Float = 54,
    Depth16UNorm = 55,
    R8UNorm = 61,
    Bgra8UNorm = 87,
    Bgra8UNormSrgb = 91,

    /// <summary>BC4: 4x4 texel blocks of 8 bytes holding one channel, read as red.</summary>
    Bc4UNorm = 80,

    /// <summary>BC7: 4x4 texel blocks of 16 bytes holding RGBA.</summary>
    Bc7UNormSrgb = 99,
}

