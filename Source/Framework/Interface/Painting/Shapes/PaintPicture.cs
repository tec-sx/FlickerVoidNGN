using System.Numerics;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A picture to fill a box with: a texture, the part of it shown (whole from 0 to 1, more where it repeats) and a tint.</summary>
public struct PaintPicture
{
    public GpuTexture Texture;
    public GpuSampler Sampler;
    public Vector2 Start;
    public Vector2 End;
    public PaintColor Tint;

    /// <summary>Whether the texture's colours are already times how solid they are, as a drawing's are.</summary>
    public bool IsPremultiplied;

    public PaintPicture(GpuTexture texture, GpuSampler sampler)
    {
        Texture = texture;
        Sampler = sampler;
        Start = Vector2.Zero;
        End = Vector2.One;
        Tint = PaintColor.White;
        IsPremultiplied = false;
    }
}
