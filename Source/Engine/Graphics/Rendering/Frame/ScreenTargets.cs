using System;

using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Rendering.Frame;

/// <summary>
/// The textures the renderer draws through on the way to its output: the scene's at the render size, and the bloom and the upscaled
/// scene at the output's size; remade when either size changes or upscaling starts or stops.
/// </summary>
public sealed class ScreenTargets : IDisposable
{
    public const PixelFormat HdrFormat = PixelFormat.Rgba16Float;
    public const PixelFormat DepthFormat = PixelFormat.Depth32Float;
    private const int MaxBloomLevels = 8;

    private readonly GraphicsDevice _device;
    private GpuTexture[] _bloom = Array.Empty<GpuTexture>();

    internal ScreenTargets(GraphicsDevice device)
    {
        _device = device;
    }

    /// <summary>The render width: the size of the scene's textures.</summary>
    public int Width { get; private set; }

    /// <summary>The render height: the size of the scene's textures.</summary>
    public int Height { get; private set; }

    public int OutputWidth { get; private set; }

    public int OutputHeight { get; private set; }

    /// <summary>The geometry pass draws into it; the screen shadows and lighting passes read it.</summary>
    public GpuTexture Depth { get; private set; } = null!;

    /// <summary>What the geometry pass leaves at every pixel for lighting.</summary>
    public GBuffer GBuffer { get; private set; } = null!;

    /// <summary>The lit scene before post-processing.</summary>
    public GpuTexture Hdr { get; private set; } = null!;

    /// <summary>Ambient occlusion in red and contact shadows in green.</summary>
    public GpuTexture ScreenShadows { get; private set; } = null!;

    /// <summary>The lit scene filled to the output's size by the upscaler; null while the scene is drawn at the output's size.</summary>
    public GpuTexture? Upscaled { get; private set; }

    /// <summary>The lit scene at the output's size, which post-processing reads: <see cref="Upscaled"/>, or <see cref="Hdr"/> without it.</summary>
    public GpuTexture Lit
    {
        get
        {
            if (Upscaled != null)
            {
                return Upscaled;
            }

            return Hdr;
        }
    }

    /// <summary>A copy of the lit scene for water and glass to see through, made the first frame either is in view; null until then.</summary>
    public GpuTexture? Behind { get; private set; }

    /// <summary>Half the output's size, then halving again; the first ends up holding the whole glow.</summary>
    public ReadOnlySpan<GpuTexture> Bloom
    {
        get { return _bloom; }
    }

    /// <summary>How many levels the bloom has for an output this high: the smallest stays a few pixels, so the glow keeps its size on screen at any resolution (8 at 1080p).</summary>
    public static int BloomLevelsFor(int outputHeight)
    {
        int positive = Math.Max(outputHeight, 1);
        double log = Math.Log2(positive);
        int levels = (int)Math.Floor(log) - 2;
        return Math.Clamp(levels, 1, MaxBloomLevels);
    }

    /// <summary>Remakes the textures when a size changes and says whether it did; the device releases old ones once the GPU is done with them.</summary>
    public bool Ensure(int width, int height, int outputWidth, int outputHeight, bool upscaled)
    {
        bool wasUpscaled = Upscaled != null;
        if (width == Width && height == Height && outputWidth == OutputWidth && outputHeight == OutputHeight && upscaled == wasUpscaled)
        {
            return false;
        }

        Dispose();
        Width = width;
        Height = height;
        OutputWidth = outputWidth;
        OutputHeight = outputHeight;
        TextureUsage readWrite = TextureUsage.ShaderRead | TextureUsage.ShaderWrite;
        TextureUsage hdrUsage = readWrite | TextureUsage.RenderTarget | TextureUsage.CopySource;
        Hdr = Create(width, height, HdrFormat, hdrUsage, "Scene HDR");
        Depth = Create(width, height, DepthFormat, TextureUsage.DepthStencil | TextureUsage.ShaderRead | TextureUsage.CopySource, "Scene depth");
        GBuffer = new GBuffer(_device, width, height);
        ScreenShadows = Create(width, height, PixelFormat.Rgba8UNorm, readWrite, "Screen shadows");
        if (upscaled)
        {
            Upscaled = Create(outputWidth, outputHeight, HdrFormat, readWrite | TextureUsage.CopyDestination, "Upscaled HDR");
        }

        int bloomLevels = BloomLevelsFor(outputHeight);
        _bloom = new GpuTexture[bloomLevels];
        for (int level = 0; level < bloomLevels; level++)
        {
            int levelWidth = Math.Max(1, outputWidth >> (level + 1));
            int levelHeight = Math.Max(1, outputHeight >> (level + 1));
            _bloom[level] = Create(levelWidth, levelHeight, HdrFormat, readWrite, "Bloom");
        }

        return true;
    }

    /// <summary>Makes <see cref="Behind"/> at the render size when it is not yet made.</summary>
    internal void EnsureBehind()
    {
        if (Behind != null)
        {
            return;
        }

        TextureUsage usage = TextureUsage.ShaderRead | TextureUsage.CopyDestination;
        Behind = Create(Width, Height, HdrFormat, usage, "Behind glass");
    }

    public void Dispose()
    {
        if (Behind != null)
        {
            Behind.Dispose();
            Behind = null;
        }

        if (Upscaled != null)
        {
            Upscaled.Dispose();
            Upscaled = null;
        }

        for (int level = 0; level < _bloom.Length; level++)
        {
            _bloom[level].Dispose();
        }

        _bloom = Array.Empty<GpuTexture>();
        if (ScreenShadows != null)
        {
            ScreenShadows.Dispose();
            GBuffer.Dispose();
            Depth.Dispose();
            Hdr.Dispose();
        }
    }

    private GpuTexture Create(int width, int height, PixelFormat format, TextureUsage usage, string name)
    {
        TextureDescription description = new TextureDescription(width, height, format, usage);
        description.Name = name;
        return _device.CreateTexture(description);
    }
}
