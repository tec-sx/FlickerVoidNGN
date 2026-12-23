using System;
using System.Numerics;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Rendering.Shadows;

/// <summary>
/// Traces the shadows of the sun and of the lamps given a channel, and the ambient light's occlusion, while the frame traces rays:
/// a ray a pixel each frame for each, from the surfaces the geometry pass drew, filtered with the frames before into the traced
/// shadows and occlusion the lighting pass reads; between the two the frame's tiles are sorted, so the filter fetches a
/// neighbourhood only where the rays disagree. Its pipelines and textures exist only while frames trace rays. While the upscaler
/// denoises the frame (<see cref="RenderContext.Denoises"/>), the lighting pass reads the frame's own rays instead, unfiltered, and
/// the filter's textures are let go.
/// </summary>
internal sealed class ShadowRayPass : IDisposable
{
    /// <summary>How many lamps' shadows a frame traces; the sun's takes the first of the four channels.</summary>
    public const int LampSlots = 3;

    private const int GroupSize = 8;

    /// <summary>A sorted tile's side in pixels, as ShadowRays.hlsl's.</summary>
    private const int TileSize = 8;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;

    // The filtered shadows and each pixel's history (the filtered occlusion, how many frames it averages and its surface's view
    // depth), this frame's and the frame before's in turn.
    private readonly GpuTexture?[] _visibility = new GpuTexture?[2];
    private readonly GpuTexture?[] _history = new GpuTexture?[2];
    private GpuPipeline? _trace;
    private GpuPipeline? _sort;
    private GpuPipeline? _filter;
    private GpuTexture? _raw;
    private GpuTexture? _rawOcclusion;
    private GpuTexture? _tiles;
    private int _width;
    private int _height;
    private int _current;
    private bool _historyKept;
    private uint _number;
    private Vector4 _previousDepthAxis;

    public ShadowRayPass(GraphicsDevice device, ShaderLibrary shaders)
    {
        _device = device;
        _shaders = shaders;
    }

    public void Prepare(RenderContext context)
    {
        if (!context.RayTracing)
        {
            Release();
            return;
        }

        bool filters = !context.Denoises;
        Ensure(context.RenderWidth, context.RenderHeight, filters);
        if (!filters)
        {
            context.RayShadows = _raw;
            context.RayOcclusion = _rawOcclusion;
            return;
        }

        if (context.ResetsHistory)
        {
            _historyKept = false;
        }

        _current = 1 - _current;
        context.RayShadows = _visibility[_current];
        context.RayOcclusion = _history[_current];
    }

    public void Execute(RenderContext context)
    {
        if (context.RayShadows == null)
        {
            return;
        }

        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        GpuTexture raw = _raw!;
        GpuTexture rawOcclusion = _rawOcclusion!;
        bool filters = !context.Denoises;
        ShadowRayConstants constants = CreateConstants(context, filters);
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(targets.GBuffer.Normal, ResourceState.ShaderRead);
        commands.Barrier(targets.GBuffer.Motion, ResourceState.ShaderRead);
        commands.Barrier(raw, ResourceState.ShaderWrite);
        commands.Barrier(rawOcclusion, ResourceState.ShaderWrite);
        commands.SetPipeline(_trace!);
        commands.PushConstants(constants);
        int groupsX = (context.RenderWidth + GroupSize - 1) / GroupSize;
        int groupsY = (context.RenderHeight + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(raw, ResourceState.ShaderRead);
        commands.Barrier(rawOcclusion, ResourceState.ShaderRead);
        _number++;
        if (!filters)
        {
            return;
        }

        GpuTexture tiles = _tiles!;
        commands.Barrier(tiles, ResourceState.ShaderWrite);
        commands.SetPipeline(_sort!);
        commands.PushConstants(constants);
        int tileGroupsX = (tiles.Description.Width + GroupSize - 1) / GroupSize;
        int tileGroupsY = (tiles.Description.Height + GroupSize - 1) / GroupSize;
        commands.Dispatch(tileGroupsX, tileGroupsY);
        commands.Barrier(tiles, ResourceState.ShaderRead);
        GpuTexture visibility = _visibility[_current]!;
        GpuTexture history = _history[_current]!;
        commands.Barrier(visibility, ResourceState.ShaderWrite);
        commands.Barrier(history, ResourceState.ShaderWrite);
        commands.SetPipeline(_filter!);
        commands.PushConstants(constants);
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(visibility, ResourceState.ShaderRead);
        commands.Barrier(history, ResourceState.ShaderRead);
        _previousDepthAxis = context.View.DepthAxis;
        _historyKept = true;
    }

    public void Dispose()
    {
        Release();
    }

    /// <summary>The trace's constants, and the filter's when it filters; without the filter, its textures are none.</summary>
    private ShadowRayConstants CreateConstants(RenderContext context, bool filters)
    {
        ShadowRayConstants constants = new ShadowRayConstants();
        constants.PreviousDepthAxis = _previousDepthAxis;
        constants.Frame = context.FrameBuffer;
        constants.Raw = _raw!.BindlessIndex;
        constants.RawOcclusion = _rawOcclusion!.BindlessIndex;
        constants.Visibility = GpuLight.None;
        constants.History = GpuLight.None;
        constants.PreviousVisibility = GpuLight.None;
        constants.PreviousHistory = GpuLight.None;
        constants.Tiles = GpuLight.None;
        if (filters)
        {
            constants.Visibility = _visibility[_current]!.BindlessIndex;
            constants.History = _history[_current]!.BindlessIndex;
            constants.Tiles = _tiles!.BindlessIndex;
        }

        if (filters && _historyKept)
        {
            int previous = 1 - _current;
            constants.PreviousVisibility = _visibility[previous]!.BindlessIndex;
            constants.PreviousHistory = _history[previous]!.BindlessIndex;
        }

        constants.Number = _number;
        float sunAngle = float.DegreesToRadians(context.Mood.SunAngle);
        constants.SunRadius = MathF.Tan(sunAngle / 2);
        constants.Lamp0 = context.GetRayShadowLamp(0);
        constants.Lamp1 = context.GetRayShadowLamp(1);
        constants.Lamp2 = context.GetRayShadowLamp(2);
        return constants;
    }

    /// <summary>
    /// Creates the pipelines the first time frames trace rays, and the textures at the frame's size, the filter's only while it
    /// filters; new textures start without history.
    /// </summary>
    private void Ensure(int width, int height, bool filters)
    {
        if (_trace == null)
        {
            ShaderBytecode trace = _shaders.Load("ShadowRays", "TraceMain");
            ComputePipelineDescription traceDescription = new ComputePipelineDescription(trace);
            traceDescription.Name = "Shadow rays";
            _trace = _device.CreateComputePipeline(traceDescription);
            ShaderBytecode sort = _shaders.Load("ShadowRays", "SortMain");
            ComputePipelineDescription sortDescription = new ComputePipelineDescription(sort);
            sortDescription.Name = "Shadow ray sort";
            _sort = _device.CreateComputePipeline(sortDescription);
            ShaderBytecode filter = _shaders.Load("ShadowRays", "FilterMain");
            ComputePipelineDescription filterDescription = new ComputePipelineDescription(filter);
            filterDescription.Name = "Shadow ray filter";
            _filter = _device.CreateComputePipeline(filterDescription);
        }

        if (_raw == null || width != _width || height != _height)
        {
            ReleaseTextures();
            _width = width;
            _height = height;
            _raw = CreateTexture(_width, _height, PixelFormat.Rgba8UNorm, "Shadow rays");
            _rawOcclusion = CreateTexture(_width, _height, PixelFormat.Rgba8UNorm, "Occlusion rays");
        }

        bool filtered = _visibility[0] != null;
        if (filters == filtered)
        {
            return;
        }

        ReleaseFiltered();
        if (!filters)
        {
            return;
        }

        _visibility[0] = CreateTexture(_width, _height, PixelFormat.Rgba16Float, "Traced shadows 0");
        _visibility[1] = CreateTexture(_width, _height, PixelFormat.Rgba16Float, "Traced shadows 1");
        _history[0] = CreateTexture(_width, _height, PixelFormat.Rgba16Float, "Traced shadow history 0");
        _history[1] = CreateTexture(_width, _height, PixelFormat.Rgba16Float, "Traced shadow history 1");
        int tilesX = (_width + TileSize - 1) / TileSize;
        int tilesY = (_height + TileSize - 1) / TileSize;
        _tiles = CreateTexture(tilesX, tilesY, PixelFormat.Rgba8UNorm, "Traced shadow tiles");
    }

    private GpuTexture CreateTexture(int width, int height, PixelFormat format, string name)
    {
        TextureDescription description = new TextureDescription(width, height, format, TextureUsage.ShaderRead | TextureUsage.ShaderWrite);
        description.Name = name;
        return _device.CreateTexture(description);
    }

    private void ReleaseTextures()
    {
        if (_raw == null)
        {
            return;
        }

        _raw.Dispose();
        _raw = null;
        _rawOcclusion!.Dispose();
        _rawOcclusion = null;
        ReleaseFiltered();
    }

    private void ReleaseFiltered()
    {
        if (_visibility[0] == null)
        {
            return;
        }

        for (int index = 0; index < 2; index++)
        {
            _visibility[index]!.Dispose();
            _visibility[index] = null;
            _history[index]!.Dispose();
            _history[index] = null;
        }

        _tiles!.Dispose();
        _tiles = null;

        _historyKept = false;
    }

    private void Release()
    {
        ReleaseTextures();
        if (_trace == null)
        {
            return;
        }

        _trace.Dispose();
        _trace = null;
        _sort!.Dispose();
        _sort = null;
        _filter!.Dispose();
        _filter = null;
    }
}
