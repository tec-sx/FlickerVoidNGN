using System;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Frame;

/// <summary>
/// What the geometry pass leaves at every pixel for the passes after it to light and tone, beside the scene's depth: the surface's
/// unlit color and coverage, its normal, its material, paint thickness and flags, its object's depth and how far it moved since
/// the frame before. Sized to the scene.
/// </summary>
public sealed class GBuffer : IDisposable
{
    /// <summary>The surface's color before any light, and in alpha how much of the pixel it covers.</summary>
    public readonly GpuTexture Albedo;

    /// <summary>The surface's world normal, folded onto an octahedron so two channels hold it.</summary>
    public readonly GpuTexture Normal;

    /// <summary>
    /// Four bytes: the low and high byte of the surface's material (its buffer's bindless index), how thick its paint stands
    /// (a painting's impasto, 1 where it hides the canvas) and its mesh's flags.
    /// </summary>
    public readonly GpuTexture Material;

    /// <summary>
    /// The view depth the pixel's object tones at: a small object's box centre, so it tones whole, the pixel's own on a big one such
    /// as the ground, and between the two for sizes between (<see cref="Rendering.ObjectDepth"/>).
    /// </summary>
    public readonly GpuTexture ObjectDepth;

    /// <summary>Where the pixel's surface stood in the frame before less where it stands now, in pixels.</summary>
    public readonly GpuTexture Motion;

    /// <summary>The targets in the order of <see cref="Formats"/>.</summary>
    public readonly GpuTexture[] Targets;

    internal GBuffer(GraphicsDevice device, int width, int height)
    {
        Albedo = Create(device, width, height, Formats[0], "G-buffer albedo");
        Normal = Create(device, width, height, Formats[1], "G-buffer normal");
        Material = Create(device, width, height, Formats[2], "G-buffer material");
        ObjectDepth = Create(device, width, height, Formats[3], "G-buffer object depth");
        Motion = Create(device, width, height, Formats[4], "G-buffer motion");
        Targets = new GpuTexture[] { Albedo, Normal, Material, ObjectDepth, Motion };
    }

    /// <summary>The targets' formats, in the order the geometry pass writes them: albedo, normal, material, object depth and motion.</summary>
    public static PixelFormat[] Formats
    {
        get
        {
            return new PixelFormat[]
            {
                PixelFormat.Rgba8UNormSrgb,
                PixelFormat.Rg16Float,
                PixelFormat.Rgba8UNorm,
                PixelFormat.R16Float,
                PixelFormat.Rg16Float,
            };
        }
    }

    public void Dispose()
    {
        for (int index = 0; index < Targets.Length; index++)
        {
            Targets[index].Dispose();
        }
    }

    private static GpuTexture Create(GraphicsDevice device, int width, int height, PixelFormat format, string name)
    {
        TextureUsage usage = TextureUsage.RenderTarget | TextureUsage.ShaderRead | TextureUsage.CopySource;
        TextureDescription description = new TextureDescription(width, height, format, usage);
        description.Name = name;
        return device.CreateTexture(description);
    }
}
