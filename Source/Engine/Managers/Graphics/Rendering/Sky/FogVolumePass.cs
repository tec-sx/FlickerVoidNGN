using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Rendering.Sky;

/// <summary>
/// Lights the fog once a frame in a small grid along the view (160 by 90 froxels, 64 slices out to the mood's fog range:
/// logarithmic in a perspective view, even in an orthographic one), with the sun through its shadow map, the cluster lights and
/// the probes (Lighting.hlsl), keeps most of the frame before's lighting by reprojecting it, and integrates every column of the
/// grid front to back, so the lighting pass reads the fog in front of any surface with one lookup. Fog volumes add their density
/// and colour to the mood's, nearest the focus first, and a drifting noise breaks both up. Its buffers exist only while the mood
/// has fog or the scene has a fog volume.
/// </summary>
internal sealed class FogVolumePass : IDisposable
{
    public const int Width = 160;
    public const int Height = 90;
    public const int Slices = 64;

    /// <summary>The fog volumes a frame takes at most, nearest the focus first.</summary>
    public const int MaxVolumes = 32;

    // A froxel holds a float4: the light scattered, and the density or the light that gets through.
    private const int CellSize = 16;
    private const int GroupSize = 8;
    private const int SliceGroup = 4;

    private readonly GraphicsDevice _device;
    private readonly GpuPipeline _light;
    private readonly GpuPipeline _integrate;
    private readonly FrameBufferRing _fog;
    private readonly GpuFogVolume[] _gpuVolumes = new GpuFogVolume[MaxVolumes];
    private GpuBuffer? _lit;
    private GpuBuffer? _history;
    private GpuBuffer? _integrated;
    private int[] _order = Array.Empty<int>();
    private float[] _distances = Array.Empty<float>();
    private bool _hasHistory;
    private uint _number;
    private float _lastTime;
    private Vector3 _drift;
    private Vector3 _windTravel;

    public FogVolumePass(GraphicsDevice device, ShaderLibrary shaders, int framesInFlight)
    {
        _device = device;
        _fog = new FrameBufferRing(device, framesInFlight, BufferUsage.ShaderRead, "Fog");
        ShaderBytecode lightShader = shaders.Load("Lighting", "FogLightMain");
        ComputePipelineDescription light = new ComputePipelineDescription(lightShader);
        light.Name = "Fog light";
        _light = device.CreateComputePipeline(light);
        ShaderBytecode integrateShader = shaders.Load("Lighting", "FogIntegrateMain");
        ComputePipelineDescription integrate = new ComputePipelineDescription(integrateShader);
        integrate.Name = "Fog integrate";
        _integrate = device.CreateComputePipeline(integrate);
    }

    /// <summary>Whether the frame has fog to light: the mood's, or a fog volume's.</summary>
    public static bool HasFog(RenderContext context)
    {
        return context.Mood.FogDensity > 0 || context.Scene.FogVolumes.Count > 0;
    }

    /// <summary>Hands the context the integrated fog before the frame is written, making the grid's buffers when fog comes and dropping them when it goes.</summary>
    public void Prepare(RenderContext context)
    {
        context.FogVolume = null;
        if (!HasFog(context))
        {
            Release();
            return;
        }

        if (_integrated == null)
        {
            _lit = CreateGrid("Fog lit");
            _history = CreateGrid("Fog history");
            _integrated = CreateGrid("Fog integrated");
            _hasHistory = false;
        }

        context.FogVolume = _integrated;
    }

    public void Execute(RenderContext context)
    {
        GpuBuffer? lit = _lit;
        GpuBuffer? history = _history;
        GpuBuffer? integrated = _integrated;
        if (context.FogVolume == null || lit == null || history == null || integrated == null)
        {
            return;
        }

        GpuBuffer fog = WriteFog(context);
        LightingConstants constants = new LightingConstants(context.FrameBuffer, 0, context.Time, false);
        constants.Lit = lit.BindlessIndex;
        constants.History = history.BindlessIndex;
        constants.Integrated = integrated.BindlessIndex;
        constants.KeepsHistory = 0;
        if (_hasHistory && !context.ResetsHistory)
        {
            constants.KeepsHistory = 1;
        }

        constants.Number = _number;
        constants.Fog = fog.BindlessIndex;
        CommandList commands = context.Commands;
        int groupsX = (Width + GroupSize - 1) / GroupSize;
        int groupsY = (Height + GroupSize - 1) / GroupSize;
        commands.Barrier(history, ResourceState.ShaderRead);
        commands.Barrier(lit, ResourceState.ShaderWrite);
        commands.SetPipeline(_light);
        commands.PushConstants(constants);
        commands.Dispatch(groupsX, groupsY, Slices / SliceGroup);
        commands.Barrier(lit, ResourceState.ShaderRead);
        commands.Barrier(integrated, ResourceState.ShaderWrite);
        commands.SetPipeline(_integrate);
        commands.PushConstants(constants);
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(integrated, ResourceState.ShaderRead);

        // This frame's light is the next frame's history.
        _lit = history;
        _history = lit;
        _hasHistory = true;
        _number++;
    }

    public void Dispose()
    {
        _light.Dispose();
        _integrate.Dispose();
        _fog.Dispose();
        Release();
    }

    private GpuBuffer CreateGrid(string name)
    {
        BufferUsage usage = BufferUsage.ShaderRead | BufferUsage.ShaderWrite;
        BufferDescription description = new BufferDescription(Width * Height * Slices * CellSize, usage);
        description.Name = name;
        return _device.CreateBuffer(description);
    }

    /// <summary>Writes the noise's drift and the fog volumes nearest the focus (or the camera) into this frame's fog buffer.</summary>
    private GpuBuffer WriteFog(RenderContext context)
    {
        LightingMood mood = context.Mood;
        float step = MathF.Max(context.Time - _lastTime, 0);
        _lastTime = context.Time;
        Vector3 wind = mood.FogWind;
        if (wind.LengthSquared() > 0)
        {
            wind = Vector3.Normalize(wind);
        }

        _drift += wind * (mood.FogWindSpeed * step);
        _windTravel += wind * step;
        Vector3 origin = context.Camera.Position;
        if (context.HasFocus)
        {
            origin = context.Focus;
        }

        FogVolumes volumes = context.Scene.FogVolumes;
        int count = SelectVolumes(volumes, origin, context.Odd);
        for (int index = 0; index < count; index++)
        {
            _gpuVolumes[index] = GpuFogVolume.From(volumes, _order[index], _windTravel);
        }

        GpuFogHeader header = new GpuFogHeader();
        header.VolumeCount = (uint)count;
        header.Noise = mood.FogNoise;
        header.NoiseScale = mood.FogNoiseScale;
        header.Drift = _drift;
        ReadOnlySpan<GpuFogHeader> headerSpan = new ReadOnlySpan<GpuFogHeader>(in header);
        ReadOnlySpan<byte> headerBytes = MemoryMarshal.AsBytes(headerSpan);
        ReadOnlySpan<GpuFogVolume> volumeSpan = new ReadOnlySpan<GpuFogVolume>(_gpuVolumes, 0, count);
        ReadOnlySpan<byte> volumeBytes = MemoryMarshal.AsBytes(volumeSpan);
        _fog.Advance();
        GpuBuffer buffer = _fog.Get(GpuFogHeader.Size + (GpuFogVolume.Size * MaxVolumes));
        buffer.Write(headerBytes, 0);
        buffer.Write(volumeBytes, GpuFogHeader.Size);
        return buffer;
    }

    /// <summary>
    /// Orders the whole rows nearest the origin first in <see cref="_order"/>; returns how many of them the frame takes. A row with
    /// a number that is not finite is left out and counted: in the fog's light it would stay for good, as most of it is kept.
    /// </summary>
    private int SelectVolumes(FogVolumes volumes, Vector3 origin, OddNumbers odd)
    {
        int total = volumes.Count;
        if (_order.Length < total)
        {
            _order = new int[total];
            _distances = new float[total];
        }

        int whole = 0;
        for (int row = 0; row < total; row++)
        {
            if (!volumes.IsWhole(row))
            {
                odd.FogVolumes++;
                continue;
            }

            Vector3 offset = volumes.Position[row] - origin;
            _order[whole] = row;
            _distances[whole] = offset.LengthSquared();
            whole++;
        }

        Array.Sort(_distances, _order, 0, whole);
        return Math.Min(whole, MaxVolumes);
    }

    private void Release()
    {
        if (_lit != null)
        {
            _lit.Dispose();
            _history!.Dispose();
            _integrated!.Dispose();
        }

        _lit = null;
        _history = null;
        _integrated = null;
        _hasHistory = false;
    }
}
