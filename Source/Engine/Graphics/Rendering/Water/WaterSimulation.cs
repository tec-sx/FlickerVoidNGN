using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>
/// What the water does near the view, on a window of the world that moves with it: a picture from above of where water lies, how deep
/// and how it flows, by which its banks are wet, and the ripples and the foam whatever touches it leaves, which run, die away and are
/// carried off. The ripples rest, and cost nothing, once nothing has touched the water for a while.
/// </summary>
internal sealed class WaterSimulation : IDisposable
{
    /// <summary>How many metres of the world the window covers each way, in how many texels.</summary>
    public const float WindowSize = 64;
    public const int Size = 512;

    private const int GroupSize = 8;
    private const int MostTouches = 256;
    private const int TouchVertices = 6;

    // The ripples' rule stays firm up to a step so long; a longer frame's rest is let go.
    private const float MostSeconds = 0.05f;

    // After so many seconds without a touch neither ring nor foam is left to see.
    private const float RestsAfter = 25;

    // Lower than any water: what the picture from above holds where there is none.
    private const float NoWater = -100000;

    private static readonly PixelFormat[] InfoFormats = new PixelFormat[] { PixelFormat.Rgba32Float };
    private static readonly PixelFormat[] RippleFormats = new PixelFormat[] { PixelFormat.Rgba16Float };

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly GpuTouch[] _touches = new GpuTouch[MostTouches];
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private int _touchCount;
    private bool _steps;
    private float _wake;
    private bool _isFresh;
    private double _time;
    private Vector2 _windowMin;
    private Vector2 _ripplesMin;
    private GpuPipeline? _infoPipeline;
    private GpuPipeline? _touchPipeline;
    private GpuPipeline? _stepPipeline;
    private GpuTexture? _info;
    private GpuTexture? _ripples;
    private GpuTexture? _ripplesBefore;

    public WaterSimulation(GraphicsDevice device, ShaderLibrary shaders)
    {
        _device = device;
        _shaders = shaders;
    }

    /// <summary>The bytes the touches of the frame take in the water's buffer.</summary>
    public ReadOnlySpan<byte> Touches
    {
        get
        {
            ReadOnlySpan<GpuTouch> touches = new ReadOnlySpan<GpuTouch>(_touches, 0, _touchCount);
            return MemoryMarshal.AsBytes(touches);
        }
    }

    /// <summary>The focus, else where the view meets the level, else the camera's place.</summary>
    public static Vector3 FindCenter(RenderContext context, float level)
    {
        if (context.HasFocus)
        {
            return context.Focus;
        }

        Vector3 center = context.Camera.Position;
        Vector4 axis = context.View.DepthAxis;
        float down = center.Y - level;
        if (axis.Y < -0.1f && down > 0)
        {
            Vector3 along = new Vector3(axis.X, axis.Y, axis.Z);
            center += along * (down / -axis.Y);
        }

        return center;
    }

    /// <summary>Moves the window to the view by whole texels; its least and most x and z.</summary>
    public Vector4 PlaceWindow(RenderContext context)
    {
        Vector3 center = FindCenter(context, context.Scene.Waters.Level[0]);
        float texel = WindowSize / Size;
        float x = MathF.Floor((center.X - (WindowSize / 2)) / texel) * texel;
        float z = MathF.Floor((center.Z - (WindowSize / 2)) / texel) * texel;
        _windowMin = new Vector2(x, z);
        return new Vector4(x, z, x + WindowSize, z + WindowSize);
    }

    /// <summary>Decides what the frame does and writes it into the frame's part of the water's buffer.</summary>
    public void Prepare(RenderContext context, WaterRows rows, ref GpuWaterFrame frame)
    {
        Ensure();
        float seconds = (float)Math.Clamp(context.Scene.Time - _time, 0, MostSeconds);
        _time = context.Scene.Time;
        GatherTouches(context);
        _wake = MathF.Max(_wake - seconds, 0);
        _isFresh = false;
        if (_touchCount > 0 && seconds > 0)
        {
            if (_wake == 0)
            {
                // What the textures hold is from another day: the touches are drawn into calm water.
                _isFresh = true;
                _ripplesMin = _windowMin;
            }

            _wake = RestsAfter;
        }

        _steps = _wake > 0 && (seconds > 0 || _ripplesMin != _windowMin);
        frame.WindowMin = _windowMin;
        frame.Info = _info!.BindlessIndex;
        frame.Ripples = GpuLight.None;
        frame.RippleSeconds = seconds;
        for (int row = 0; row < rows.Count; row++)
        {
            frame.WetHeight = MathF.Max(frame.WetHeight, rows.Data[row].Look.WetHeight);
            frame.FoamLife = MathF.Max(frame.FoamLife, rows.Data[row].Look.FoamLife);
        }

        if (_wake == 0)
        {
            return;
        }

        if (_steps)
        {
            GpuTexture before = _ripples!;
            _ripples = _ripplesBefore;
            _ripplesBefore = before;
        }

        frame.Ripples = _ripples!.BindlessIndex;
        frame.RipplesBefore = _ripplesBefore!.BindlessIndex;
        frame.RipplesMin = _ripplesMin;
        _ripplesMin = _windowMin;
    }

    public void Execute(RenderContext context, WaterRows rows)
    {
        DrawInfo(context, rows);
        if (!_steps)
        {
            return;
        }

        CommandList commands = context.Commands;
        GpuTexture before = _ripplesBefore!;
        WaterConstants constants = new WaterConstants();
        constants.Frame = context.FrameBuffer;
        if (_touchCount > 0)
        {
            LoadAction kept = _isFresh ? LoadAction.Clear : LoadAction.Load;
            Begin(commands, before, kept, Vector4.Zero);
            commands.SetPipeline(_touchPipeline!);
            commands.PushConstants(constants);
            commands.Draw(TouchVertices, _touchCount);
            commands.EndRendering();
        }

        commands.Barrier(before, ResourceState.ShaderRead);
        GpuTexture ripples = _ripples!;
        commands.Barrier(ripples, ResourceState.ShaderWrite);
        commands.SetPipeline(_stepPipeline!);
        constants.Output = ripples.BindlessIndex;
        commands.PushConstants(constants);
        commands.Dispatch(Size / GroupSize, Size / GroupSize);
        commands.Barrier(ripples, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        if (_info == null)
        {
            return;
        }

        _infoPipeline!.Dispose();
        _touchPipeline!.Dispose();
        _stepPipeline!.Dispose();
        _info.Dispose();
        _ripples!.Dispose();
        _ripplesBefore!.Dispose();
        _info = null;
        _wake = 0;
    }

    private void DrawInfo(RenderContext context, WaterRows rows)
    {
        CommandList commands = context.Commands;
        GpuTexture info = _info!;
        Vector4 dry = new Vector4(NoWater, -1, 0, 0);
        Begin(commands, info, LoadAction.Clear, dry);
        commands.SetPipeline(_infoPipeline!);
        WaterConstants constants = new WaterConstants();
        constants.Frame = context.FrameBuffer;
        for (int row = 0; row < rows.Count; row++)
        {
            rows.Draw(commands, constants, row);
        }

        commands.EndRendering();
        commands.Barrier(info, ResourceState.ShaderRead);
    }

    private void Begin(CommandList commands, GpuTexture target, LoadAction load, Vector4 clear)
    {
        commands.Barrier(target, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(target, load, clear);
        commands.BeginRendering(_target);
        Viewport viewport = new Viewport(0, 0, Size, Size);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, Size, Size);
    }

    private void GatherTouches(RenderContext context)
    {
        TouchPoints touches = context.Scene.Touches;
        _touchCount = 0;
        for (int row = 0; row < touches.Count && _touchCount < MostTouches; row++)
        {
            if (!touches.IsWhole(row))
            {
                context.Odd.Touches++;
                continue;
            }

            Vector3 position = touches.Position[row];
            float x = position.X - _windowMin.X;
            float z = position.Z - _windowMin.Y;
            if (x < 0 || z < 0 || x > WindowSize || z > WindowSize)
            {
                continue;
            }

            ref GpuTouch touch = ref _touches[_touchCount];
            touch.Position = position;
            touch.Radius = touches.Radius[row];
            touch.Velocity = touches.Velocity[row];
            _touchCount++;
        }
    }

    private void Ensure()
    {
        if (_info != null)
        {
            return;
        }

        ShaderBytecode infoVertex = _shaders.Load("WaterSimulation", "InfoVertex");
        ShaderBytecode infoPixel = _shaders.Load("WaterSimulation", "InfoPixel");
        GraphicsPipelineDescription info = new GraphicsPipelineDescription(infoVertex, infoPixel, InfoFormats);
        info.CullMode = CullMode.None;
        info.Name = "Water from above";
        _infoPipeline = _device.CreateGraphicsPipeline(info);
        ShaderBytecode touchVertex = _shaders.Load("WaterSimulation", "TouchVertex");
        ShaderBytecode touchPixel = _shaders.Load("WaterSimulation", "TouchPixel");
        GraphicsPipelineDescription touch = new GraphicsPipelineDescription(touchVertex, touchPixel, RippleFormats);
        touch.CullMode = CullMode.None;
        touch.Blend = BlendMode.Additive;
        touch.Name = "Water touches";
        _touchPipeline = _device.CreateGraphicsPipeline(touch);
        ShaderBytecode stepShader = _shaders.Load("WaterSimulation", "StepMain");
        ComputePipelineDescription step = new ComputePipelineDescription(stepShader);
        step.Name = "Water ripples";
        _stepPipeline = _device.CreateComputePipeline(step);
        TextureDescription above = new TextureDescription(Size, Size, InfoFormats[0], TextureUsage.RenderTarget | TextureUsage.ShaderRead);
        above.Name = "Water from above";
        _info = _device.CreateTexture(above);
        TextureUsage usage = TextureUsage.RenderTarget | TextureUsage.ShaderRead | TextureUsage.ShaderWrite;
        TextureDescription ripples = new TextureDescription(Size, Size, RippleFormats[0], usage);
        ripples.Name = "Water ripples";
        _ripples = _device.CreateTexture(ripples);
        _ripplesBefore = _device.CreateTexture(ripples);
    }
}
