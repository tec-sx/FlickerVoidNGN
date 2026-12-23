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

    // The coarsest cell of a following grid, by whose whole steps it moves, so its vertices never slide over the waves.
    private const float FollowingStep = 16;

    private static readonly PixelFormat[] SurfaceFormats = new PixelFormat[]
    {
        PixelFormat.Rgba16Float, PixelFormat.Rg16Float, PixelFormat.R16Float, PixelFormat.Rg16Float,
    };

    private const int PaintSize = 512;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly FrameBufferRing _data;
    private readonly GpuWater[] _rows = new GpuWater[WaterSurfaces.Capacity];
    private readonly GpuBuffer?[] _indices = new GpuBuffer?[WaterSurfaces.Capacity];
    private readonly int[] _firstIndex = new int[WaterSurfaces.Capacity];
    private readonly int[] _indexCount = new int[WaterSurfaces.Capacity];
    private readonly ColorTarget[] _targets = new ColorTarget[4];
    private int _count;
    private float _time;
    private GpuPipeline? _drawPipeline;
    private GpuPipeline? _shadePipeline;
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
    }

    /// <summary>Whether it holds any pipeline or texture.</summary>
    public bool Holds
    {
        get
        {
            return _drawPipeline != null;
        }
    }

    /// <summary>Gathers the surfaces in view and writes what the shaders read of them; run before the frame's data is written, which names it.</summary>
    public void Prepare(RenderContext context)
    {
        _count = 0;
        WaterSurfaces waters = context.Scene.Waters;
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

        GatherRows(context, waters);
        if (_count == 0)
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
        ReadOnlySpan<GpuWaterFrame> header = new ReadOnlySpan<GpuWaterFrame>(in frame);
        ReadOnlySpan<byte> headerBytes = MemoryMarshal.AsBytes(header);
        ReadOnlySpan<GpuWater> rows = new ReadOnlySpan<GpuWater>(_rows, 0, _count);
        ReadOnlySpan<byte> rowBytes = MemoryMarshal.AsBytes(rows);
        _data.Advance();
        GpuBuffer data = _data.Get(headerBytes.Length + rowBytes.Length);
        data.Write(headerBytes);
        data.Write(rowBytes, headerBytes.Length);
        context.Water = data.BindlessIndex;
    }

    public void Execute(RenderContext context)
    {
        if (_count == 0)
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

    public void Dispose()
    {
        Release();
        _data.Dispose();
    }

    private void GatherRows(RenderContext context, WaterSurfaces waters)
    {
        Frustum frustum = new Frustum(context.View.ViewProjection);
        for (int row = 0; row < waters.Count; row++)
        {
            if (!waters.IsWhole(row))
            {
                context.Odd.Waters++;
                continue;
            }

            bool follows = waters.Type[row] == WaterSurfaceType.Following;
            ref readonly MeshPlace place = ref context.Meshes.GetPlace(waters.Mesh[row]);
            if (place.Buffer == null || (!follows && !frustum.Intersects(waters.Box[row])))
            {
                continue;
            }

            ref GpuWater gpu = ref _rows[_count];
            gpu = new GpuWater();
            gpu.Waves = waters.Waves[row];
            gpu.Look = waters.Look[row];
            gpu.Level = waters.Level[row];
            gpu.Share = waters.Share[row];
            gpu.Drift = waters.Drift[row];
            gpu.MapPlace = waters.MapPlace[row];
            gpu.Map = LightGatherPass.GetIndexOrNone(context.Textures, waters.Map[row]);
            gpu.NormalMap = LightGatherPass.GetIndexOrNone(context.Textures, waters.NormalMap[row]);
            gpu.FoamMap = LightGatherPass.GetIndexOrNone(context.Textures, waters.FoamMap[row]);
            gpu.Type = (uint)waters.Type[row];
            gpu.Vertices = place.Buffer.BindlessIndex;
            gpu.Positions = place.Vertices.Positions;
            gpu.Attributes = place.Vertices.Attributes;
            if (follows)
            {
                gpu.Origin = FindOrigin(context, gpu.Level);
            }

            _indices[_count] = place.Buffer;
            _firstIndex[_count] = place.FirstIndex;
            _indexCount[_count] = place.IndexCount;
            _count++;
        }
    }

    // A following grid stands round the focus, else round where the view meets the water, else under the camera.
    private static Vector2 FindOrigin(RenderContext context, float level)
    {
        Vector3 center = context.Camera.Position;
        if (context.HasFocus)
        {
            center = context.Focus;
        }
        else
        {
            Vector4 axis = context.View.DepthAxis;
            float down = center.Y - level;
            if (axis.Y < -0.1f && down > 0)
            {
                Vector3 along = new Vector3(axis.X, axis.Y, axis.Z);
                center += along * (down / -axis.Y);
            }
        }

        float x = MathF.Round(center.X / FollowingStep) * FollowingStep;
        float z = MathF.Round(center.Z / FollowingStep) * FollowingStep;
        return new Vector2(x, z);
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
        for (int row = 0; row < _count; row++)
        {
            constants.Row = (uint)row;
            commands.PushConstants(constants);
            commands.SetIndexBuffer(_indices[row]!, IndexFormat.UInt32);
            commands.DrawIndexed(_indexCount[row], 1, _firstIndex[row]);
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
            ShaderBytecode shadeShader = _shaders.Load("WaterShading", "ComputeMain");
            ComputePipelineDescription shade = new ComputePipelineDescription(shadeShader);
            shade.Name = "Water shading";
            _shadePipeline = _device.CreateComputePipeline(shade);
            TextureUsage paintUsage = TextureUsage.ShaderRead | TextureUsage.ShaderWrite | TextureUsage.CopySource | TextureUsage.CopyDestination;
            int levels = TextureDescription.CountMipLevels(PaintSize, PaintSize);
            TextureDescription paint = new TextureDescription(PaintSize, PaintSize, PixelFormat.Rgba16Float, paintUsage, levels);
            paint.Name = "Water paint";
            _paint = _device.CreateTexture(paint);
            _painted = false;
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
    }
}
