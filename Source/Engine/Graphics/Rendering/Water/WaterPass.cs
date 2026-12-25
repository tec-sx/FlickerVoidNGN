using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Rendering.Sky;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>
/// Draws the scene's water over the lit scene, after the sky and before glass: the lit scene and its depth are copied first, for the
/// water to be seen through; then the surfaces in view are drawn into the depth, the motion and a target of their own; then every
/// pixel of water is shaded once. Its pipelines and textures exist only while the scene has water.
/// </summary>
internal sealed class WaterPass : IDisposable
{
    private const int GroupSize = 8;

    private static readonly PixelFormat[] SurfaceFormats = new PixelFormat[]
    {
        PixelFormat.Rgba16Float, PixelFormat.Rg16Float, PixelFormat.R16Float, PixelFormat.Rg16Float,
    };

    private const int PaintSize = 512;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly FrameBufferRing _data;
    private readonly WaterRows _rows = new WaterRows();
    private readonly WaterSimulation _simulation;
    private readonly Underwater _under;
    private readonly ColorTarget[] _targets = new ColorTarget[4];
    private float _time;
    private GpuPipeline? _drawPipeline;
    private GpuPipeline? _shadePipeline;
    private bool _shadesWithRays;
    private GpuTexture? _surface;
    private GpuTexture? _depthBehind;

    // The ripples and the foam of looks that name no paintings, made on the GPU in the first frame of water.
    private GpuTexture? _paint;
    private bool _painted;

    public WaterPass(GraphicsDevice device, ShaderLibrary shaders, int framesInFlight)
    {
        _device = device;
        _shaders = shaders;
        _data = new FrameBufferRing(device, framesInFlight, BufferUsage.ShaderRead, "Water");
        _simulation = new WaterSimulation(device, shaders);
        _under = new Underwater(device, shaders);
    }

    /// <summary>Whether it holds any pipeline or texture.</summary>
    public bool Holds
    {
        get
        {
            return _drawPipeline != null;
        }
    }

    /// <summary>Finds whether the eye may be in the water; run before the lights are gathered, as under water the sun's shadow map is walked through.</summary>
    public void FindEye(RenderContext context)
    {
        _under.FindEye(context);
    }

    /// <summary>
    /// Has rays meet what the water in view may mirror: whatever stands in the view turned over at each surface's level. Run before the
    /// draws are gathered.
    /// </summary>
    public static void CullMirrored(RenderContext context)
    {
        WaterSurfaces waters = context.Scene.Waters;
        if (waters.Count == 0 || !context.RayTracing || !context.DrawsWater)
        {
            return;
        }

        MeshInstances meshes = context.Scene.Meshes;
        int count = meshes.Count;
        ReadOnlySpan<float> x = new ReadOnlySpan<float>(meshes.BoundsX, 0, count);
        ReadOnlySpan<float> y = new ReadOnlySpan<float>(meshes.BoundsY, 0, count);
        ReadOnlySpan<float> z = new ReadOnlySpan<float>(meshes.BoundsZ, 0, count);
        ReadOnlySpan<float> radius = new ReadOnlySpan<float>(meshes.BoundsRadius, 0, count);
        Span<int> room = context.GetCasterRoom(count);
        byte[] use = context.RowUse;
        Frustum view = new Frustum(context.View.ViewProjection);
        for (int row = 0; row < waters.Count; row++)
        {
            Bounds box = waters.Box[row];
            if (!waters.IsWhole(row) || (waters.Type[row] != WaterSurfaceType.Following && !view.Intersects(box)))
            {
                continue;
            }

            float level = waters.Type[row] == WaterSurfaceType.Ribbon ? (box.Min.Y + box.Max.Y) / 2 : waters.Level[row];
            Plane surface = new Plane(Vector3.UnitY, -level);
            Matrix4x4 turned = Matrix4x4.CreateReflection(surface) * context.View.ViewProjection;
            Frustum mirror = new Frustum(turned);
            int found = mirror.CullSpheres(x, y, z, radius, room);
            for (int index = 0; index < found; index++)
            {
                int mesh = room[index];
                if ((meshes.Flags[mesh] & MeshFlags.OutlineOnly) == 0 && y[mesh] + radius[mesh] > level)
                {
                    use[mesh] = (byte)(use[mesh] | RenderContext.InRays);
                }
            }
        }
    }

    /// <summary>Gathers the surfaces in view and writes what the shaders read of them; run before the frame's data is written, which names it.</summary>
    public void Prepare(RenderContext context)
    {
        WaterSurfaces waters = context.Scene.Waters;
        _rows.Count = 0;
        _rows.AnyInView = false;
        if (waters.Count == 0 || !context.DrawsWater)
        {
            Release();
            return;
        }

        float before = _time;
        _time = (float)(context.Scene.Time % WaterWaves.Period);
        if (context.ResetsHistory)
        {
            before = _time;
        }

        Vector4 window = _simulation.PlaceWindow(context);
        _rows.Gather(context, window, _under);
        if (_rows.Count == 0)
        {
            return;
        }

        Ensure(context);
        LightingMood mood = context.Mood;
        RenderScene scene = context.Scene;
        GpuWaterFrame frame = new GpuWaterFrame();
        frame.SkyMask = GpuLight.None;
        float north = 0;
        if (scene.HasSky)
        {
            frame.SkyMask = LightGatherPass.GetIndexOrNone(context.Textures, scene.Sky.Mask);
            north = scene.Sky.North;
        }

        frame.Sky = GpuSky.From(mood, north);
        frame.Sky.SunDiscIntensity = 0;
        frame.Sky.MoonDiscIntensity = 0;
        frame.Grade = Grading.From(mood);
        frame.Canvas = LightGatherPass.GetIndexOrNone(context.Textures, context.Canvas);
        frame.CanvasTint = mood.CanvasTint;
        frame.WrapSampler = context.Sampler.BindlessIndex;
        frame.Time = _time;
        frame.PreviousTime = before;
        frame.Surface = _surface!.BindlessIndex;
        frame.DepthBehind = _depthBehind!.BindlessIndex;
        frame.Paint = _paint!.BindlessIndex;
        _simulation.Prepare(context, _rows, ref frame);
        _under.Prepare(context, ref frame);
        ReadOnlySpan<GpuWater> rows = new ReadOnlySpan<GpuWater>(_rows.Data, 0, _rows.Count);
        ReadOnlySpan<byte> rowBytes = MemoryMarshal.AsBytes(rows);
        ReadOnlySpan<byte> touches = _simulation.Touches;
        int touchesAt = GpuWaterFrame.Size + rowBytes.Length;
        frame.Touches = (uint)touchesAt;
        ReadOnlySpan<GpuWaterFrame> header = new ReadOnlySpan<GpuWaterFrame>(in frame);
        ReadOnlySpan<byte> headerBytes = MemoryMarshal.AsBytes(header);
        _data.Advance();
        GpuBuffer data = _data.Get(touchesAt + touches.Length);
        data.Write(headerBytes);
        data.Write(rowBytes, headerBytes.Length);
        data.Write(touches, touchesAt);
        context.Water = data.BindlessIndex;
    }

    /// <summary>Moves the water near the view on: run before the lighting, which wets its banks by it.</summary>
    public void Simulate(RenderContext context)
    {
        if (_rows.Count > 0)
        {
            _simulation.Execute(context, _rows);
        }
    }

    public void Execute(RenderContext context)
    {
        if (!_rows.AnyInView && !context.EyeInWater)
        {
            return;
        }

        if (!_painted)
        {
            Paint(context.Commands);
            _painted = true;
        }

        CopyBehind(context);
        DrawSurfaces(context);
        Shade(context);
    }

    /// <summary>Lays the water over an eye in it: run after the rain, the beams and the haze, which are the air's.</summary>
    public void DrawUnder(RenderContext context)
    {
        _under.Execute(context, _rows);
    }

    public void Dispose()
    {
        Release();
        _data.Dispose();
    }

    private void Paint(CommandList commands)
    {
        ShaderBytecode shader = _shaders.Load("WaterPaint", "ComputeMain");
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = "Water paint";
        using GpuPipeline pipeline = _device.CreateComputePipeline(description);
        GpuTexture paint = _paint!;
        commands.Barrier(paint, ResourceState.ShaderWrite);
        commands.SetPipeline(pipeline);
        WaterConstants constants = new WaterConstants();
        constants.Output = paint.BindlessIndex;
        commands.PushConstants(constants);
        commands.Dispatch(PaintSize / GroupSize, PaintSize / GroupSize);
        commands.Barrier(paint, ResourceState.CopyDestination);
        commands.FillMipLevels(paint);
        commands.Barrier(paint, ResourceState.ShaderRead);
    }

    private void CopyBehind(RenderContext context)
    {
        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        GpuTexture behind = targets.Behind!;
        GpuTexture depthBehind = _depthBehind!;
        commands.Barrier(targets.Hdr, ResourceState.CopySource);
        commands.Barrier(behind, ResourceState.CopyDestination);
        commands.Barrier(targets.Depth, ResourceState.CopySource);
        commands.Barrier(depthBehind, ResourceState.CopyDestination);
        commands.CopyTexture(targets.Hdr, behind);
        commands.CopyTexture(targets.Depth, depthBehind);
        commands.Barrier(behind, ResourceState.ShaderRead);
        commands.Barrier(depthBehind, ResourceState.ShaderRead);
        commands.Barrier(targets.Depth, ResourceState.DepthWrite);
    }

    private void DrawSurfaces(RenderContext context)
    {
        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        GBuffer gBuffer = targets.GBuffer;
        GpuTexture surface = _surface!;
        commands.Barrier(surface, ResourceState.RenderTarget);
        commands.Barrier(gBuffer.Normal, ResourceState.RenderTarget);
        commands.Barrier(gBuffer.ObjectDepth, ResourceState.RenderTarget);
        commands.Barrier(gBuffer.Motion, ResourceState.RenderTarget);
        _targets[0] = new ColorTarget(surface, LoadAction.Clear, Vector4.Zero);
        _targets[1] = new ColorTarget(gBuffer.Normal, LoadAction.Load);
        _targets[2] = new ColorTarget(gBuffer.ObjectDepth, LoadAction.Load);
        _targets[3] = new ColorTarget(gBuffer.Motion, LoadAction.Load);
        DepthTarget depth = new DepthTarget(targets.Depth, LoadAction.Load);
        commands.BeginRendering(_targets, depth);
        Viewport viewport = new Viewport(0, 0, context.RenderWidth, context.RenderHeight);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.RenderWidth, context.RenderHeight);
        commands.SetPipeline(_drawPipeline!);
        WaterConstants constants = new WaterConstants();
        constants.Frame = context.FrameBuffer;
        for (int row = 0; row < _rows.Count; row++)
        {
            if (_rows.InView[row])
            {
                _rows.Draw(commands, constants, row);
            }
        }

        commands.EndRendering();
        commands.Barrier(surface, ResourceState.ShaderRead);
        commands.Barrier(gBuffer.Normal, ResourceState.ShaderRead);
        commands.Barrier(gBuffer.ObjectDepth, ResourceState.ShaderRead);
        commands.Barrier(gBuffer.Motion, ResourceState.ShaderRead);
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
    }

    private void Shade(RenderContext context)
    {
        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        commands.Barrier(targets.Hdr, ResourceState.ShaderWrite);
        commands.SetPipeline(_shadePipeline!);
        WaterConstants constants = new WaterConstants();
        constants.Frame = context.FrameBuffer;
        constants.Output = targets.Hdr.BindlessIndex;
        commands.PushConstants(constants);
        int groupsX = (targets.Width + GroupSize - 1) / GroupSize;
        int groupsY = (targets.Height + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
    }

    private void Ensure(RenderContext context)
    {
        if (_drawPipeline == null)
        {
            ShaderBytecode vertexShader = _shaders.Load("WaterSurface", "VertexMain");
            ShaderBytecode pixelShader = _shaders.Load("WaterSurface", "PixelMain");
            GraphicsPipelineDescription draw = new GraphicsPipelineDescription(vertexShader, pixelShader, SurfaceFormats);
            draw.CullMode = CullMode.None;
            draw.DepthFormat = ScreenTargets.DepthFormat;
            draw.Depth = new DepthState(true, true);
            draw.Name = "Water surface";
            _drawPipeline = _device.CreateGraphicsPipeline(draw);
            TextureUsage paintUsage = TextureUsage.ShaderRead | TextureUsage.ShaderWrite | TextureUsage.CopySource | TextureUsage.CopyDestination;
            int levels = TextureDescription.CountMipLevels(PaintSize, PaintSize);
            TextureDescription paint = new TextureDescription(PaintSize, PaintSize, PixelFormat.Rgba16Float, paintUsage, levels);
            paint.Name = "Water paint";
            _paint = _device.CreateTexture(paint);
            _painted = false;
        }

        if (_shadePipeline == null || _shadesWithRays != context.RayTracing)
        {
            if (_shadePipeline != null)
            {
                _shadePipeline.Dispose();
            }

            _shadesWithRays = context.RayTracing;
            string name = _shadesWithRays ? "WaterShadingRays" : "WaterShading";
            ShaderBytecode shadeShader = _shaders.Load(name, "ComputeMain");
            ComputePipelineDescription shade = new ComputePipelineDescription(shadeShader);
            shade.Name = "Water shading";
            _shadePipeline = _device.CreateComputePipeline(shade);
        }

        ScreenTargets targets = context.Targets;
        targets.EnsureBehind();
        if (_surface != null && _surface.Description.Width == targets.Width && _surface.Description.Height == targets.Height)
        {
            return;
        }

        ReleaseTargets();
        TextureDescription surface = new TextureDescription(targets.Width, targets.Height, SurfaceFormats[0], TextureUsage.RenderTarget | TextureUsage.ShaderRead);
        surface.Name = "Water surface";
        _surface = _device.CreateTexture(surface);
        TextureUsage depthUsage = TextureUsage.DepthStencil | TextureUsage.ShaderRead | TextureUsage.CopyDestination;
        TextureDescription depth = new TextureDescription(targets.Width, targets.Height, ScreenTargets.DepthFormat, depthUsage);
        depth.Name = "Depth behind water";
        _depthBehind = _device.CreateTexture(depth);
    }

    private void ReleaseTargets()
    {
        if (_surface != null)
        {
            _surface.Dispose();
            _depthBehind!.Dispose();
            _surface = null;
            _depthBehind = null;
        }
    }

    private void Release()
    {
        if (_drawPipeline != null)
        {
            _drawPipeline.Dispose();
            _shadePipeline!.Dispose();
            _paint!.Dispose();
            _drawPipeline = null;
            _shadePipeline = null;
            _paint = null;
        }

        ReleaseTargets();
        _simulation.Dispose();
        _under.Dispose();
    }
}
