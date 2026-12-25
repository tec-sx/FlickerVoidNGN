using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Painting;

/// <summary>
/// Paints lists on the GPU: the one pipeline that draws every shape, made when it is, and the outlines' curves kept in the GPU's own
/// memory, those added since the last drawing sent before the next. Surfaces draw with it.
/// </summary>
public sealed class PaintRenderer : IDisposable
{
    /// <summary>What a surface holds: a display's own colours, alpha premultiplied.</summary>
    public const PixelFormat Format = PixelFormat.Rgba8UNorm;

    /// <summary>Where the shaders are built to.</summary>
    public const string ContentFolder = "Framework/Painting";

    /// <summary>The outlines whose numbers the lists drawn hold.</summary>
    public readonly OutlineTable Outlines;

    internal readonly GraphicsDevice Device;

    /// <summary>Draws a list, and one with glitches or ripples in it, whose shader is three times as long.</summary>
    internal readonly GpuPipeline Pipeline;
    internal readonly GpuPipeline WarpPipeline;

    private GpuBuffer _curves;
    private int _sent;
    private bool _disposed;

    public PaintRenderer(GraphicsDevice device, ShaderLibrary shaders, OutlineTable outlines)
    {
        Device = device;
        Outlines = outlines;
        Pipeline = CreatePipeline(shaders, "PixelMain", "Paint");
        WarpPipeline = CreatePipeline(shaders, "PixelWarpMain", "Paint warped");
        _curves = CreateCurves(1 << 18);
    }

    /// <summary>The outlines' curves on the GPU, with all the table holds by now.</summary>
    internal GpuBuffer SendOutlines()
    {
        ReadOnlySpan<uint> words = Outlines.Words;
        if (words.Length == _sent)
        {
            return _curves;
        }

        long size = (long)words.Length * sizeof(uint);
        if (size > _curves.Description.Size)
        {
            long larger = _curves.Description.Size;
            while (larger < size)
            {
                larger *= 2;
            }

            _curves.Dispose();
            _curves = CreateCurves(larger);
            _sent = 0;
        }

        ReadOnlySpan<byte> added = MemoryMarshal.AsBytes(words.Slice(_sent));
        Device.Upload(_curves, (long)_sent * sizeof(uint), added);
        _sent = words.Length;
        return _curves;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _curves.Dispose();
        Pipeline.Dispose();
        WarpPipeline.Dispose();
    }

    private GpuPipeline CreatePipeline(ShaderLibrary shaders, string pixelEntry, string name)
    {
        ShaderBytecode vertexShader = shaders.Load("Paint", "VertexMain");
        ShaderBytecode pixelShader = shaders.Load("Paint", pixelEntry);
        PixelFormat[] formats = new PixelFormat[] { Format };
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        description.CullMode = CullMode.None;
        description.Blend = BlendMode.Premultiplied;
        description.Name = name;
        return Device.CreateGraphicsPipeline(description);
    }

    private GpuBuffer CreateCurves(long size)
    {
        BufferDescription description = new BufferDescription(size, BufferUsage.ShaderRead | BufferUsage.CopyDestination);
        description.Name = "Paint outlines";
        return Device.CreateBuffer(description);
    }
}
