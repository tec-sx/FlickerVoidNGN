using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Samplers;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lens;

/// <summary>
/// Draws the mood's lens flare, after Froyok's, from the scene at half the output's size into a texture at a quarter of it, which
/// post-processing adds: the bright light above the threshold, blurred, copied into the ghosts and the halo, tinted from the middle
/// to the edge; and, with a glare, a star of three streaks on each of the brightest points (Glare.hlsl). Its pipelines are made the
/// first time a flare is drawn, and its textures exist only while one is.
/// </summary>
internal sealed class LensFlarePass : IDisposable
{
    private const int GroupSize = 8;

    /// <summary>The most bright points that shine a star; the rest are left out.</summary>
    private const int MaxGlarePoints = 1024;

    private const int GlareStreaks = 3;
    private const int GlarePointsSize = 16 + (MaxGlarePoints * 32);

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly FrameBufferRing _ghostData;
    private readonly GpuFlareGhost[] _ghosts = new GpuFlareGhost[LensFlare.MaxGhosts];
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private GpuPipeline? _threshold;
    private GpuPipeline? _blur;
    private GpuPipeline? _ghostCopies;
    private GpuPipeline? _finish;
    private GpuPipeline? _findGlare;
    private GpuPipeline? _drawGlare;
    private GpuBuffer? _glarePoints;
    private GpuBuffer? _zero;
    private GpuTexture? _ping;
    private GpuTexture? _pong;
    private GpuTexture? _flare;

    public LensFlarePass(GraphicsDevice device, ShaderLibrary shaders, int framesInFlight)
    {
        _device = device;
        _shaders = shaders;
        _ghostData = new FrameBufferRing(device, framesInFlight, BufferUsage.ShaderRead, "Flare ghosts");
    }

    /// <summary>
    /// Draws the flare from the scene at half the output's size, in the ShaderRead state; returns the flare at a quarter of the
    /// output's size, left readable.
    /// </summary>
    public GpuTexture Run(CommandList commands, GpuTexture halfScene, LensFlare flare, LightingMood mood, GpuSampler clamp, int outputWidth, int outputHeight)
    {
        EnsurePipelines();
        EnsureTextures(Math.Max(1, outputWidth >> 2), Math.Max(1, outputHeight >> 2));
        GpuTexture ping = _ping!;
        GpuTexture pong = _pong!;
        GpuTexture target = _flare!;
        _ghostData.Advance();
        int count = Math.Clamp(flare.GhostCount, 0, LensFlare.MaxGhosts);
        for (int index = 0; index < count; index++)
        {
            _ghosts[index].Color = flare.GhostColors[index];
            _ghosts[index].Scale = flare.GhostScales[index];
        }

        GpuBuffer data = _ghostData.Get(LensFlare.MaxGhosts * GpuFlareGhost.Size);
        int written = Math.Max(count, 1);
        ReadOnlySpan<GpuFlareGhost> ghosts = new ReadOnlySpan<GpuFlareGhost>(_ghosts, 0, written);
        ReadOnlySpan<byte> ghostBytes = MemoryMarshal.AsBytes(ghosts);
        data.Write(ghostBytes);

        FlareConstants settings = new FlareConstants();
        settings.Sampler = clamp.BindlessIndex;
        settings.Ghosts = data.BindlessIndex;
        settings.GhostCount = (uint)count;
        settings.Threshold = mood.FlareThreshold;
        settings.ThresholdRange = mood.FlareThresholdRange;
        settings.Intensity = mood.FlareIntensity;
        settings.ChromaShift = flare.ChromaShift;
        settings.EdgeFade = flare.EdgeFade;
        settings.HaloRadius = flare.HaloRadius;
        settings.HaloWidth = flare.HaloWidth;
        settings.CenterColor = flare.CenterColor;
        settings.HaloIntensity = flare.HaloIntensity;
        settings.EdgeColor = flare.EdgeColor;
        settings.HaloChroma = flare.HaloChroma;
        settings.Aspect = (float)target.Description.Width / target.Description.Height;
        Dispatch(commands, _threshold!, halfScene, ping, settings);
        bool glares = flare.GlareIntensity > 0;
        GlareConstants glare = new GlareConstants();
        if (glares)
        {
            glare = CreateGlare(ping, flare, mood);
            FindGlare(commands, ping, glare);
        }

        Dispatch(commands, _blur!, ping, pong, settings);
        Dispatch(commands, _ghostCopies!, pong, ping, settings);
        Dispatch(commands, _finish!, ping, target, settings);
        if (glares)
        {
            DrawGlare(commands, target, glare);
        }

        return target;
    }

    /// <summary>Lets the flare's textures go while no flare is drawn.</summary>
    public void Release()
    {
        if (_flare == null)
        {
            return;
        }

        _flare.Dispose();
        _flare = null;
        _pong!.Dispose();
        _pong = null;
        _ping!.Dispose();
        _ping = null;
    }

    public void Dispose()
    {
        Release();
        _ghostData.Dispose();
        if (_threshold == null)
        {
            return;
        }

        _zero!.Dispose();
        _glarePoints!.Dispose();
        _drawGlare!.Dispose();
        _findGlare!.Dispose();
        _finish!.Dispose();
        _ghostCopies!.Dispose();
        _blur!.Dispose();
        _threshold.Dispose();
    }

    private void EnsurePipelines()
    {
        if (_threshold != null)
        {
            return;
        }

        _threshold = CreateCompute("Flare", "ThresholdMain", "Flare threshold");
        _blur = CreateCompute("Flare", "BlurMain", "Flare blur");
        _ghostCopies = CreateCompute("Flare", "GhostsMain", "Flare ghosts");
        _finish = CreateCompute("Flare", "FinishMain", "Flare finish");
        _findGlare = CreateCompute("Glare", "FindMain", "Glare find");
        ShaderBytecode vertex = _shaders.Load("Glare", "VertexMain");
        ShaderBytecode pixel = _shaders.Load("Glare", "PixelMain");
        PixelFormat[] formats = new PixelFormat[] { ScreenTargets.HdrFormat };
        GraphicsPipelineDescription draw = new GraphicsPipelineDescription(vertex, pixel, formats);
        draw.CullMode = CullMode.None;
        draw.Blend = BlendMode.Additive;
        draw.Name = "Glare";
        _drawGlare = _device.CreateGraphicsPipeline(draw);
        BufferUsage pointsUsage = BufferUsage.ShaderRead | BufferUsage.ShaderWrite | BufferUsage.CopyDestination;
        BufferDescription points = new BufferDescription(GlarePointsSize, pointsUsage, MemoryLocation.Gpu);
        points.Name = "Glare points";
        _glarePoints = _device.CreateBuffer(points);
        BufferDescription zero = new BufferDescription(sizeof(uint), BufferUsage.CopySource, MemoryLocation.Upload);
        zero.Name = "Glare zero";
        _zero = _device.CreateBuffer(zero);
        byte[] nothing = new byte[sizeof(uint)];
        _zero.Write(nothing);
    }

    private void EnsureTextures(int width, int height)
    {
        GpuTexture? existing = _flare;
        if (existing != null && existing.Description.Width == width && existing.Description.Height == height)
        {
            return;
        }

        Release();
        TextureUsage readWrite = TextureUsage.ShaderRead | TextureUsage.ShaderWrite;
        _ping = CreateTexture(width, height, readWrite, "Flare ping");
        _pong = CreateTexture(width, height, readWrite, "Flare pong");
        _flare = CreateTexture(width, height, readWrite | TextureUsage.RenderTarget, "Flare");
    }

    private GpuTexture CreateTexture(int width, int height, TextureUsage usage, string name)
    {
        TextureDescription description = new TextureDescription(width, height, ScreenTargets.HdrFormat, usage);
        description.Name = name;
        return _device.CreateTexture(description);
    }

    private GpuPipeline CreateCompute(string shader, string entryPoint, string name)
    {
        ShaderBytecode bytecode = _shaders.Load(shader, entryPoint);
        ComputePipelineDescription description = new ComputePipelineDescription(bytecode);
        description.Name = name;
        return _device.CreateComputePipeline(description);
    }

    private GlareConstants CreateGlare(GpuTexture source, LensFlare flare, LightingMood mood)
    {
        GlareConstants constants = new GlareConstants();
        constants.Source = source.BindlessIndex;
        constants.Points = _glarePoints!.BindlessIndex;
        constants.Width = (uint)source.Description.Width;
        constants.Height = (uint)source.Description.Height;
        constants.Threshold = flare.GlareThreshold;
        constants.Intensity = flare.GlareIntensity * mood.FlareIntensity;
        constants.Length = flare.GlareLength;
        constants.StreakWidth = flare.GlareWidth;
        constants.Angle = flare.GlareAngle;
        constants.Aspect = (float)source.Description.Width / source.Description.Height;
        return constants;
    }

    private void FindGlare(CommandList commands, GpuTexture source, in GlareConstants constants)
    {
        GpuBuffer points = _glarePoints!;
        commands.Barrier(points, ResourceState.CopyDestination);
        commands.CopyBuffer(_zero!, 0, points, 0, sizeof(uint));
        commands.Barrier(points, ResourceState.ShaderWrite);
        commands.SetPipeline(_findGlare!);
        commands.PushConstants(constants);
        int blocksX = (source.Description.Width + 1) / 2;
        int blocksY = (source.Description.Height + 1) / 2;
        commands.Dispatch((blocksX + GroupSize - 1) / GroupSize, (blocksY + GroupSize - 1) / GroupSize);
        commands.Barrier(points, ResourceState.ShaderRead);
    }

    private void DrawGlare(CommandList commands, GpuTexture flare, in GlareConstants constants)
    {
        commands.Barrier(flare, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(flare, LoadAction.Load);
        commands.BeginRendering(_target);
        int width = flare.Description.Width;
        int height = flare.Description.Height;
        Viewport viewport = new Viewport(0, 0, width, height);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, width, height);
        commands.SetPipeline(_drawGlare!);
        commands.PushConstants(constants);
        commands.Draw(6, MaxGlarePoints * GlareStreaks);
        commands.EndRendering();
        commands.Barrier(flare, ResourceState.ShaderRead);
    }

    private static void Dispatch(CommandList commands, GpuPipeline pipeline, GpuTexture source, GpuTexture destination, FlareConstants settings)
    {
        commands.SetPipeline(pipeline);
        commands.Barrier(destination, ResourceState.ShaderWrite);
        settings.SourceTexel = new Vector2(1f / source.Description.Width, 1f / source.Description.Height);
        settings.DestinationSize = new Vector2(destination.Description.Width, destination.Description.Height);
        settings.Source = source.BindlessIndex;
        settings.Destination = destination.BindlessIndex;
        commands.PushConstants(settings);
        int groupsX = (destination.Description.Width + GroupSize - 1) / GroupSize;
        int groupsY = (destination.Description.Height + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(destination, ResourceState.ShaderRead);
    }
}
