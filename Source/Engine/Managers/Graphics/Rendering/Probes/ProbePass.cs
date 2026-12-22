using System;
using System.Numerics;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Probes;

/// <summary>
/// Finds the probes a frame lights with, and while the frame traces rays traces the scene's first irradiance volume's probes live,
/// as dynamic diffuse global illumination does (Majercik et al. 2019): every frame each probe, or the next
/// <see cref="MostTraced"/> of a bigger volume, sends rays over the sphere, finds the light each meets (ProbeRays.hlsl), lit by the
/// probes themselves too so light bounces on from frame to frame, and folds them into its light and its map of distances, keeping
/// most of the frames before. Otherwise a frame lights with another renderer's live probes or with those baked for the scene's
/// first volume that has them. Its pipelines and buffers exist only while it traces.
/// </summary>
internal sealed class ProbePass : IDisposable
{
    /// <summary>The rays each probe traces a frame while live.</summary>
    public const int LiveRays = 128;

    /// <summary>The rays each probe traces a bounce while baking.</summary>
    public const int BakeRays = 1024;

    /// <summary>
    /// The most probes a frame traces: those of a bigger volume take turns, so neither the cost nor the rays' memory (8 MB live,
    /// 64 MB baking) grows with it.
    /// </summary>
    public const int MostTraced = 2048;

    // How much of its light and distances a live probe keeps from the frames before.
    private const float Hysteresis = 0.97f;

    private const int GroupSize = 64;

    // A ray's direction and distance, then the light it met.
    private const int RaySize = 32;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private GpuPipeline? _trace;
    private GpuPipeline? _update;
    private GpuBuffer? _rays;
    private ProbeGrid _live;
    private bool _hasLive;
    private bool _traces;
    private bool _history;
    private uint _number;
    private int _next;
    private ProbeGrid _bake;
    private bool _bakes;
    private IrradianceProbes? _uploaded;
    private GpuBuffer? _baked;
    private readonly LogCategory _log;
    private int _toldVolume = -1;

    public ProbePass(GraphicsDevice device, ShaderLibrary shaders, LogCategory log)
    {
        _device = device;
        _shaders = shaders;
        _log = log;
    }

    /// <summary>Whether the last frame traced probes live, which a renderer sharing them lights with too.</summary>
    public bool HasLive
    {
        get { return _hasLive && _traces; }
    }

    public ProbeGrid Live
    {
        get { return _live; }
    }

    /// <summary>
    /// Bakes the grid in place of the scene's volumes while frames trace rays: each round traces it with <see cref="BakeRays"/> rays
    /// a probe and keeps nothing of the round before but the light the rays meet, so each adds a bounce; starts from dark probes.
    /// </summary>
    public void StartBake(in ProbeGrid grid)
    {
        ReleaseLive();
        _bake = grid;
        _bakes = true;
    }

    public void StopBake()
    {
        _bakes = false;
        ReleaseLive();
    }

    public void Prepare(RenderContext context, ProbePass? from)
    {
        _traces = false;
        ProbeGrid grid;
        context.HasProbes = Find(context, from, out grid);
        context.Probes = grid;
        context.TracesProbes = _traces;
        context.BakesProbes = _traces && _bakes;
    }

    public void Execute(RenderContext context)
    {
        if (!_traces)
        {
            return;
        }

        int rays = LiveRays;
        float hysteresis = Hysteresis;
        if (_bakes)
        {
            rays = BakeRays;
            hysteresis = 0;
        }

        if (!_history)
        {
            hysteresis = 0;
        }

        GpuBuffer probes = _live.Buffer!;
        GpuBuffer rayBuffer = _rays!;
        ProbeRayConstants constants = new ProbeRayConstants();
        constants.Frame = context.FrameBuffer;
        constants.Rays = rayBuffer.BindlessIndex;
        constants.Probes = probes.BindlessIndex;
        constants.RayCount = (uint)rays;
        constants.Number = _number;
        constants.Hysteresis = hysteresis;
        constants.First = (uint)_next;
        int traced = Math.Min(MostTraced, _live.Count - _next);
        CommandList commands = context.Commands;
        commands.Barrier(probes, ResourceState.ShaderRead);
        commands.Barrier(rayBuffer, ResourceState.ShaderWrite);
        commands.SetPipeline(_trace!);
        commands.PushConstants(constants);
        commands.Dispatch((rays + GroupSize - 1) / GroupSize, traced);
        commands.Barrier(rayBuffer, ResourceState.ShaderRead);
        commands.Barrier(probes, ResourceState.ShaderWrite);
        commands.SetPipeline(_update!);
        commands.PushConstants(constants);
        commands.Dispatch(traced);
        commands.Barrier(probes, ResourceState.ShaderRead);
        _number++;
        _next += traced;
        if (_next == _live.Count)
        {
            _next = 0;
            _history = true;
        }
    }

    /// <summary>Records a copy of the traced probes, laid out as <see cref="IrradianceProbes.WriteTo"/> lays them out, into the buffer.</summary>
    public void CopyProbes(CommandList commands, GpuBuffer destination)
    {
        GpuBuffer? probes = _live.Buffer;
        if (probes == null)
        {
            throw new InvalidOperationException("No probes were traced to copy.");
        }

        commands.Barrier(probes, ResourceState.CopySource);
        commands.CopyBuffer(probes, 0, destination, 0, probes.Description.Size);
    }

    public void Dispose()
    {
        Release();
        ReleaseBaked();
    }

    private bool Find(RenderContext context, ProbePass? from, out ProbeGrid grid)
    {
        if (_bakes && context.RayTracing)
        {
            grid = Track(_bake);
            return true;
        }

        grid = new ProbeGrid();
        if (!context.LightsByProbes)
        {
            Release();
            return false;
        }

        CountOdd(context.Scene.ProbeVolumes, context.Odd);

        if (from != null)
        {
            Release();
            if (from.HasLive)
            {
                grid = from.Live;
                return true;
            }

            return FindBaked(context.Scene.ProbeVolumes, out grid);
        }

        ProbeVolumes volumes = context.Scene.ProbeVolumes;
        if (!context.RayTracing || !context.LiveProbes || volumes.Count == 0 || !IsWhole(volumes, 0))
        {
            Release();
            return FindBaked(volumes, out grid);
        }

        ProbeGrid first = new ProbeGrid(volumes.Center[0], volumes.Size[0], volumes.CountX[0], volumes.CountY[0], volumes.CountZ[0]);
        grid = Track(first);
        return true;
    }

    /// <summary>The first volume with baked probes, uploaded when they are other probes than the last uploaded.</summary>
    private bool FindBaked(ProbeVolumes volumes, out ProbeGrid grid)
    {
        grid = new ProbeGrid();
        bool told = false;
        for (int row = 0; row < volumes.Count; row++)
        {
            IrradianceProbes? probes = volumes.Baked[row];
            if (probes == null || !IsWhole(volumes, row))
            {
                continue;
            }

            if (probes.CountX != volumes.CountX[row] || probes.CountY != volumes.CountY[row] || probes.CountZ != volumes.CountZ[row])
            {
                if (!told)
                {
                    TellOtherCounts(volumes.Id[row]);
                    told = true;
                }

                continue;
            }

            grid = new ProbeGrid(volumes.Center[row], volumes.Size[row], probes.CountX, probes.CountY, probes.CountZ);
            grid.Buffer = Upload(probes);
            return true;
        }

        return false;
    }

    // The volumes' arrays take any number the level above writes; a volume lights only with a box of a size above 0 whose numbers
    // are all numbers, and with as many probes as a volume holds.
    internal static bool IsWhole(ProbeVolumes volumes, int row)
    {
        Vector3 center = volumes.Center[row];
        Vector3 size = volumes.Size[row];
        bool sized = size.X > 0 && size.Y > 0 && size.Z > 0;
        bool counted = IrradianceProbes.Holds(volumes.CountX[row], volumes.CountY[row], volumes.CountZ[row]);
        return Finite.Is(center) && Finite.Is(size) && sized && counted;
    }

    // The volumes whose box holds a number that is not finite, which the renderer tells of.
    private static void CountOdd(ProbeVolumes volumes, OddNumbers odd)
    {
        for (int row = 0; row < volumes.Count; row++)
        {
            if (!Finite.Is(volumes.Center[row]) || !Finite.Is(volumes.Size[row]))
            {
                odd.ProbeVolumes++;
            }
        }
    }

    // A volume whose counts were changed after its bake lights with the ambient light alone, as one never baked; the first such
    // volume of a frame is told, once.
    private void TellOtherCounts(int volume)
    {
        if (_toldVolume == volume || !_log.IsOn(LogLevel.Warning))
        {
            return;
        }

        _toldVolume = volume;
        Span<char> buffer = stackalloc char[128];
        LogText text = new LogText(buffer);
        text.Append("Probe volume ");
        text.Append(volume);
        text.Append(" has other counts than its baked probes and lights without them; bake it again.");
        _log.Write(LogLevel.Warning, text.AsSpan());
    }

    // The device releases the old buffer once the GPU is done with it.
    private GpuBuffer Upload(IrradianceProbes probes)
    {
        if (ReferenceEquals(probes, _uploaded))
        {
            return _baked!;
        }

        ReleaseBaked();
        byte[] bytes = new byte[probes.ByteCount];
        probes.WriteTo(bytes);
        BufferDescription description = new BufferDescription(bytes.Length, BufferUsage.ShaderRead);
        description.Name = "Irradiance probes";
        _baked = _device.CreateBuffer(description, bytes);
        _uploaded = probes;
        return _baked;
    }

    /// <summary>The grid's live probes, made dark and without history the first frame it is traced, or when it moves or changes.</summary>
    private ProbeGrid Track(in ProbeGrid grid)
    {
        if (!_hasLive || !_live.Matches(grid))
        {
            ReleaseLive();
            IrradianceProbes dark = new IrradianceProbes(grid.CountX, grid.CountY, grid.CountZ);
            byte[] bytes = new byte[dark.ByteCount];
            dark.WriteTo(bytes);
            BufferDescription description = new BufferDescription(bytes.Length, BufferUsage.ShaderRead | BufferUsage.ShaderWrite | BufferUsage.CopySource);
            description.Name = "Live probes";
            _live = grid;
            _live.Buffer = _device.CreateBuffer(description, bytes);
            _hasLive = true;
            _history = false;
            _next = 0;
        }

        int rayCount = LiveRays;
        if (_bakes)
        {
            rayCount = BakeRays;
        }

        long raysSize = (long)Math.Min(grid.Count, MostTraced) * rayCount * RaySize;
        EnsureRays(raysSize);
        EnsurePipelines();
        _traces = true;
        return _live;
    }

    /// <summary>A buffer for the frame's rays at least that big; a bigger one replaces a smaller one, released once the GPU is done with it.</summary>
    private void EnsureRays(long size)
    {
        if (_rays != null && _rays.Description.Size >= size)
        {
            return;
        }

        if (_rays != null)
        {
            _rays.Dispose();
        }

        BufferDescription description = new BufferDescription(size, BufferUsage.ShaderRead | BufferUsage.ShaderWrite);
        description.Name = "Probe rays";
        _rays = _device.CreateBuffer(description);
    }

    private void EnsurePipelines()
    {
        if (_trace != null)
        {
            return;
        }

        ShaderBytecode trace = _shaders.Load("ProbeRays", "TraceMain");
        ComputePipelineDescription traceDescription = new ComputePipelineDescription(trace);
        traceDescription.Name = "Probe rays";
        _trace = _device.CreateComputePipeline(traceDescription);
        ShaderBytecode update = _shaders.Load("ProbeRays", "UpdateMain");
        ComputePipelineDescription updateDescription = new ComputePipelineDescription(update);
        updateDescription.Name = "Probe update";
        _update = _device.CreateComputePipeline(updateDescription);
    }

    private void ReleaseLive()
    {
        GpuBuffer? probes = _live.Buffer;
        if (probes != null)
        {
            probes.Dispose();
        }

        _live = new ProbeGrid();
        _hasLive = false;
        if (_rays != null)
        {
            _rays.Dispose();
            _rays = null;
        }
    }

    private void ReleaseBaked()
    {
        if (_baked != null)
        {
            _baked.Dispose();
            _baked = null;
        }

        _uploaded = null;
    }

    private void Release()
    {
        ReleaseLive();
        if (_trace == null)
        {
            return;
        }

        _trace.Dispose();
        _trace = null;
        _update!.Dispose();
        _update = null;
    }
}
