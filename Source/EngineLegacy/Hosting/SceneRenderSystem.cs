using System.Diagnostics;

using Arch.Core;
using Arch.System;

using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Presentation;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Platform.Windowing;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Silk.NET.Input;
using Silk.NET.Maths;

namespace FlickerVoid.EngineLegacy.Hosting;

/// <summary>
/// Draws the world to the window each frame with a scene renderer and an optional overlay, following the window's size, and times the frames;
/// the frame limit closes the window, and so does Escape unless the game takes it (<see cref="CloseOnEscape"/>). It takes pictures of
/// the scene as drawn, before the overlay, for whoever asks.
/// </summary>
public sealed class SceneRenderSystem : ISystem<GameTime>, IScenePictures
{
    private const int FramesInFlight = SceneRenderer.MaxFramesInFlight;

    private readonly IGameWindow _window;
    private readonly IGraphicsDevice _device;
    private readonly World _world;
    private readonly SceneRenderer _renderer;
    private readonly int _frameLimit;
    private readonly ISwapchain _swapchain;
    private readonly ICommandList[] _commandLists = new ICommandList[FramesInFlight];
    private readonly Stopwatch _clock = new();
    private readonly IFrameOverlay? _overlay;
    private readonly FrameReadback _readback;
    private Action<ScenePicture>? _pictureAsked;
    private LightingMood? _sourceMood;
    private bool _presented;
    private bool _disposed;

    public SceneRenderSystem(IGameWindow window, IGraphicsDevice device, World world, Func<PixelFormat, SceneRenderer> createRenderer, int frameLimit, Func<PixelFormat, SceneRenderer, IFrameOverlay?> createOverlay)
    {
        _window = window;
        _device = device;
        _world = world;
        _frameLimit = frameLimit;
        Vector2D<int> size = window.Size;
        SwapchainDescription swapchainDescription = new(window.Native, size.X, size.Y) { Name = "Window" };
        _swapchain = device.CreateSwapchain(swapchainDescription);
        _renderer = createRenderer(_swapchain.Format);
        _overlay = createOverlay(_swapchain.Format, _renderer);
        _readback = new FrameReadback(device, FramesInFlight);

        for (int index = 0; index < FramesInFlight; index++)
        {
            _commandLists[index] = device.CreateCommandList();
        }
    }

    public SceneRenderer Renderer => _renderer;

    /// <summary>Raised once, when the first frame has been sent to the window.</summary>
    public event Action? FirstFramePresented;

    public IFrameOverlay? Overlay => _overlay;

    /// <summary>Whether the window's frames wait for the display's refresh (<see cref="ISwapchain.VSync"/>).</summary>
    public bool VSync
    {
        get => _swapchain.VSync;
        set => _swapchain.VSync = value;
    }

    public int Frames { get; private set; }

    /// <summary>
    /// Gives the mood to draw each frame with, or null to leave the renderer's alone. The renderer takes the mood when it is another
    /// object than the frame before gave, so a mood tweaked in place, as the debug panel does, stays until the source's changes.
    /// </summary>
    public Func<LightingMood>? MoodSource { get; set; }

    /// <summary>Where it notes the time its interface, drawing and wait for the screen take each frame; null notes nothing.</summary>
    public FrameTimes? Times { get; init; }

    /// <summary>Whether Escape closes the window; a game that gives Escape to its own menus turns it off and closes the window itself.</summary>
    public bool CloseOnEscape { get; set; } = true;

    /// <summary>The mean time between frames after the first, which pays for loading and compiling.</summary>
    public TimeSpan AverageFrameTime
    {
        get
        {
            if (Frames < 2)
            {
                return TimeSpan.Zero;
            }

            return _clock.Elapsed / (Frames - 1);
        }
    }

    /// <summary>Asks for a picture of the next frame's scene, without the overlay, handed over once the GPU has drawn it.</summary>
    public void TakePicture(Action<ScenePicture> taken) => _pictureAsked += taken;

    public void Initialize()
    {
    }

    public void BeforeUpdate(in GameTime t)
    {
    }

    public void Update(in GameTime t)
    {
        Frames++;
        if (Frames == 2)
        {
            _clock.Start();
        }
        Vector2D<int> size = _window.Size;
        bool visible = size.X > 0 && size.Y > 0;
        if (visible && (size.X != _swapchain.Width || size.Y != _swapchain.Height))
        {
            _swapchain.Resize(size.X, size.Y);
        }

        TakeMood();
        long start = Stopwatch.GetTimestamp();
        _overlay?.Update((float)t.Elapsed.TotalSeconds);
        TimeSpan overlayElapsed = Stopwatch.GetElapsedTime(start);
        Times?.AddInterface(overlayElapsed.TotalMilliseconds);
        if (visible)
        {
            Render();
        }

        bool limitReached = _frameLimit > 0 && Frames >= _frameLimit;
        bool escaped = CloseOnEscape && _window.Input.WasPressed(Key.Escape);
        if (escaped || limitReached)
        {
            _window.Close();
        }
    }

    public void AfterUpdate(in GameTime t)
    {
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _device.WaitIdle();
        _readback.FinishAll();
        _readback.Dispose();
        foreach (ICommandList commands in _commandLists)
        {
            commands.Dispose();
        }

        _overlay?.Dispose();
        _renderer.Dispose();
        _swapchain.Dispose();
    }

    private void TakeMood()
    {
        if (MoodSource is null)
        {
            return;
        }

        LightingMood mood = MoodSource();
        if (!ReferenceEquals(mood, _sourceMood))
        {
            _sourceMood = mood;
            _renderer.Mood = mood;
        }
    }

    private void Render()
    {
        long start = Stopwatch.GetTimestamp();
        ITexture backBuffer = _swapchain.AcquireNextTexture();
        int slot = Frames % FramesInFlight;
        ICommandList commands = _commandLists[slot];
        commands.Begin();
        _readback.Finish(slot);
        long drawing = Stopwatch.GetTimestamp();
        Times?.AddWaiting(Stopwatch.GetElapsedTime(start, drawing).TotalMilliseconds);
        _renderer.Render(commands, _world, backBuffer);
        if (_pictureAsked is { } taken)
        {
            _pictureAsked = null;
            _readback.Copy(commands, backBuffer, slot, taken);
        }

        if (_overlay is not null)
        {
            long overlay = Stopwatch.GetTimestamp();
            commands.BeginTimer("Overlay");
            _overlay.Draw(commands, backBuffer);
            commands.EndTimer();
            Times?.AddInterface(Stopwatch.GetElapsedTime(overlay).TotalMilliseconds);
            drawing += Stopwatch.GetTimestamp() - overlay;
        }

        commands.Barrier(backBuffer, ResourceState.Present);
        commands.End();
        _device.Submit(commands);
        long presenting = Stopwatch.GetTimestamp();
        Times?.AddDrawing(Stopwatch.GetElapsedTime(drawing, presenting).TotalMilliseconds);
        _swapchain.Present();
        Times?.AddWaiting(Stopwatch.GetElapsedTime(presenting).TotalMilliseconds);
        if (!_presented)
        {
            _presented = true;
            FirstFramePresented?.Invoke();
        }
    }
}
