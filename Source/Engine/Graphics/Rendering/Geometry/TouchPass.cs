using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Water;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// How far the plants near the view are pushed aside, on a window of the world that moves with it: what touches the ground presses them
/// away and along its way, and they stand up again behind it. A texel keeps its place in the picture while the window moves, so
/// nothing is copied; the picture rests, and costs nothing, once every plant stands.
/// </summary>
internal sealed class TouchPass : IDisposable
{
    /// <summary>How many metres of the world the window covers each way, in how many texels.</summary>
    public const float WindowSize = 64;
    public const int Size = 256;

    private const int GroupSize = 8;
    private const int MostTouches = 128;

    // A plant pressed flat stands again after so many seconds; Touch.hlsl raises them at this pace.
    private const float RestsAfter = 4;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly FrameBufferRing _buffers;
    private readonly GpuTouch[] _touches = new GpuTouch[MostTouches];
    private GpuPipeline? _pipeline;
    private GpuTexture? _picture;
    private GpuTexture? _pictureBefore;
    private TouchConstants _constants;
    private Vector2 _windowMin;
    private double _time;
    private float _wake;
    private bool _steps;

    public TouchPass(GraphicsDevice device, ShaderLibrary shaders, int framesInFlight)
    {
        _device = device;
        _shaders = shaders;
        _buffers = new FrameBufferRing(device, framesInFlight, BufferUsage.ShaderRead, "Touches");
    }

    /// <summary>Gathers the touches on the window and names the picture the frame's plants read, if any is still pressed.</summary>
    public void Prepare(RenderContext context)
    {
        _buffers.Advance();
        double time = context.Scene.Time;
        float seconds = (float)Math.Clamp(time - _time, 0, 0.1);
        _time = time;
        _steps = false;
        context.TouchMap = GpuLight.None;
        if (_wake == 0 && context.Scene.Touches.Count == 0)
        {
            return;
        }

        Vector2 windowBefore = _windowMin;
        Vector3 center = WaterSimulation.FindCenter(context, 0);
        float texel = WindowSize / Size;
        _windowMin.X = MathF.Floor((center.X - (WindowSize / 2)) / texel) * texel;
        _windowMin.Y = MathF.Floor((center.Z - (WindowSize / 2)) / texel) * texel;
        int count = GatherTouches(context);
        bool rested = _wake == 0;
        _wake = MathF.Max(_wake - seconds, 0);
        if (count > 0)
        {
            _wake = RestsAfter;
        }

        if (_wake == 0)
        {
            return;
        }

        Ensure();
        _steps = seconds > 0 || rested || windowBefore != _windowMin;
        if (_steps)
        {
            GpuTexture before = _picture!;
            _picture = _pictureBefore;
            _pictureBefore = before;
            if (rested)
            {
                // What the pictures hold is from another day: out of the window, so the step starts from plants that stand.
                windowBefore = new Vector2(float.MaxValue);
            }

            ReadOnlySpan<GpuTouch> touches = new ReadOnlySpan<GpuTouch>(_touches, 0, count);
            GpuBuffer buffer = _buffers.Get(MostTouches * GpuTouch.Size);
            buffer.Write(MemoryMarshal.AsBytes(touches));
            _constants.WindowMin = _windowMin;
            _constants.WindowMinBefore = windowBefore;
            _constants.Touches = buffer.BindlessIndex;
            _constants.Count = (uint)count;
            _constants.Before = _pictureBefore!.BindlessIndex;
            _constants.Output = _picture!.BindlessIndex;
            _constants.Seconds = seconds;
        }

        context.TouchMap = _picture!.BindlessIndex;
        context.TouchRect = new Vector4(_windowMin.X, _windowMin.Y, 1 / WindowSize, 1 / WindowSize);
    }

    public void Execute(RenderContext context)
    {
        if (!_steps)
        {
            return;
        }

        CommandList commands = context.Commands;
        commands.Barrier(_pictureBefore!, ResourceState.ShaderRead);
        commands.Barrier(_picture!, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline!);
        commands.PushConstants(_constants);
        commands.Dispatch(Size / GroupSize, Size / GroupSize);
        commands.Barrier(_picture!, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        _buffers.Dispose();
        _pipeline?.Dispose();
        _picture?.Dispose();
        _pictureBefore?.Dispose();
    }

    private int GatherTouches(RenderContext context)
    {
        TouchPoints touches = context.Scene.Touches;
        int count = 0;
        for (int row = 0; row < touches.Count && count < MostTouches; row++)
        {
            // The water tells of a row that is not whole; here it is only left out.
            if (!touches.IsWhole(row))
            {
                continue;
            }

            Vector3 position = touches.Position[row];
            float x = position.X - _windowMin.X;
            float z = position.Z - _windowMin.Y;
            if (x < 0 || z < 0 || x > WindowSize || z > WindowSize)
            {
                continue;
            }

            _touches[count].Position = position;
            _touches[count].Radius = touches.Radius[row];
            _touches[count].Velocity = touches.Velocity[row];
            count++;
        }

        return count;
    }

    private void Ensure()
    {
        if (_pipeline is not null)
        {
            return;
        }

        ShaderBytecode step = _shaders.Load("Touch", "TouchMain");
        ComputePipelineDescription pipeline = new ComputePipelineDescription(step);
        pipeline.Name = "Touches";
        _pipeline = _device.CreateComputePipeline(pipeline);
        TextureDescription picture = new TextureDescription(Size, Size, PixelFormat.Rgba16Float, TextureUsage.ShaderRead | TextureUsage.ShaderWrite);
        picture.Name = "Touches";
        _picture = _device.CreateTexture(picture);
        _pictureBefore = _device.CreateTexture(picture);
    }
}
