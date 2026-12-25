using System;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Presentation;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics;

/// <summary>
/// The window, the GPU and the frame: it opens the window (or none, to draw off screen), the device and the window's swapchain, and
/// hands out each frame's command list and back buffer between <see cref="BeginFrame"/> and <see cref="EndFrame"/>.
/// </summary>
public sealed class GraphicsManager : IDisposable
{
    /// <summary>
    /// The most frames a second while the window is not in front or is minimized: under 20 ms each, as music is put in line only
    /// some 20 ms ahead of what is heard.
    /// </summary>
    public const int BackgroundFrameRate = 60;

    /// <summary>Null when drawing off screen.</summary>
    public readonly Window? Window;

    public readonly GraphicsDevice Device;

    /// <summary>What the device is, as it was opened.</summary>
    public readonly GraphicsInfo Info;

    /// <summary>The <c>window.</c> variables; null without a window.</summary>
    public readonly WindowSettings? WindowSettings;

    /// <summary>The <c>r.</c> variables, which a program applies to its renderers; the manager follows <c>r.VSync</c> itself.</summary>
    public readonly GraphicsSettings Settings;

    /// <summary>The window's back buffers; null without a window, or where nothing can be drawn into it (SDL's dummy driver).</summary>
    public readonly Swapchain? Swapchain;

    /// <summary>The engine's compiled shaders, in <see cref="ShaderLibrary.EngineFolder"/>.</summary>
    public readonly ShaderLibrary Shaders;

    /// <summary>The textures on the GPU, by handle.</summary>
    public readonly TextureTable Textures;

    /// <summary>The materials on the GPU, by handle.</summary>
    public readonly MaterialTable Materials;

    /// <summary>The meshes on the GPU, by handle.</summary>
    public readonly MeshTable Meshes;

    private readonly LogCategory _log;
    private readonly ResourceManager _resources;
    private readonly int _framesInFlight;
    private readonly CommandListRing _commands;
    private CommandList? _frame;
    private GpuTexture? _target;
    private bool _resized;
    private bool _toldSurfaceLost;
    private bool _disposed;

    /// <summary>
    /// Opens what the options ask for, the window in the mode and at the size <c>window.Mode</c> and <c>window.Size</c> give and its
    /// back buffers waiting for the display as <c>r.VSync</c> says, which settings applied before may have set; the window writes what
    /// the devices do into <paramref name="input"/> when it is given, and the variables join <paramref name="configuration"/>.
    /// </summary>
    public GraphicsManager(GraphicsOptions options, ResourceManager resources, ConfigurationManager configuration, MemoryManager memory, InputEvents? input, LogCategory log)
    {
        _log = log;
        _resources = resources;
        _framesInFlight = options.FramesInFlight;
        Shaders = new ShaderLibrary(resources, ShaderLibrary.EngineFolder);
        Settings = new GraphicsSettings(options.VSync);
        Settings.Register(configuration);
        Settings.Changed += ApplySettings;
        if (options.Window != null)
        {
            // The variables join first, taking what the settings files gave, so the window opens as they say.
            WindowSettings = new WindowSettings(options.Window.Mode, options.Window.Size);
            WindowSettings.Register(configuration);
            WindowOptions opened = new WindowOptions();
            opened.Title = options.Window.Title;
            opened.Visible = options.Window.Visible;
            opened.Mode = WindowSettings.CurrentMode;
            opened.Size = WindowSettings.CurrentSize;
            Window = new Window(opened, input, log);
            WindowSettings.Changed += ApplyWindowSettings;
            Window.Resized += OnResized;
        }

        try
        {
            if (options.Device.Adapter.Length == 0)
            {
                options.Device.Adapter = Settings.Adapter.Text;
            }

            Device = new GraphicsDevice(options.Device, log);
        }
        catch
        {
            if (Window != null)
            {
                Window.Dispose();
            }

            throw;
        }

        Info = Device.GetInfo();
        if (Window != null && Window.Handles.System != WindowSystem.None && Device.CanPresent)
        {
            SwapchainDescription description = new SwapchainDescription(Window.Handles, Window.Size.Width, Window.Size.Height);
            description.VSync = Settings.VSync.Boolean;
            description.Name = "Window";
            Swapchain = Device.CreateSwapchain(description);
        }
        else if (Window != null && _log.IsOn(LogLevel.Warning))
        {
            _log.Write(LogLevel.Warning, "Nothing can be drawn into this window; frames are recorded and shown nowhere.");
        }

        _commands = new CommandListRing(Device, options.FramesInFlight);
        Textures = new TextureTable(Device, resources, memory, log);
        Materials = new MaterialTable(Device, resources, Textures, Shaders, log);
        Meshes = new MeshTable(Device, resources, memory, Textures, log);
        IrradianceProbesLoader probes = new IrradianceProbesLoader(resources, memory);
        string[] probeExtensions = new string[] { ".slprobes" };
        ResourceType<IrradianceProbes> probeKind = ResourceType.Binary("Irradiance probes", probes, probeExtensions);
        resources.Register(probeKind);
        CoatLoader coats = new CoatLoader();
        ResourceType<Coat> coatKind = ResourceType.Binary("Coat", coats, new string[] { Coat.Extension });
        resources.Register(coatKind);
    }

    /// <summary>A renderer for one view, such as the game's or an editor viewport's, drawing into targets of the format; dispose it before the manager.</summary>
    public Renderer CreateRenderer(PixelFormat colorFormat)
    {
        return new Renderer(Device, _resources, Shaders, Meshes, Materials, Textures, colorFormat, _framesInFlight, _log);
    }

    /// <summary>Raised when the window's size in pixels changed; the back buffers follow at the next frame.</summary>
    public event Action<WindowSize>? Resized;

    /// <summary>The most frames to begin a second now, 0 for no limit: <c>r.MaxFps</c>, and no more than <see cref="BackgroundFrameRate"/> while the window is behind.</summary>
    public int MaxFrameRate
    {
        get
        {
            int most = Settings.MaxFps.Integer;
            if (Window == null || Window.IsInFront || (most > 0 && most < BackgroundFrameRate))
            {
                return most;
            }

            return BackgroundFrameRate;
        }
    }

    /// <summary>
    /// Whether the graphics device is gone (see <see cref="GraphicsDevice.IsLost"/>). No frame begins after that, and the loop above
    /// ends: <c>EngineCore.BeginFrame</c> returns false.
    /// </summary>
    public bool IsDeviceLost
    {
        get
        {
            return Device.IsLost;
        }
    }

    /// <summary>
    /// Starts a frame: the command list to record it in, begun, and the back buffer to draw into (null off screen). Returns null, with
    /// no frame to record, while the window is minimized, while its swapchain has no back buffer to give (out of date again right
    /// after it was made anew, as while the window is dragged, or its surface lost) and once the device is lost.
    /// </summary>
    public CommandList? BeginFrame(out GpuTexture? target)
    {
        target = null;
        if (_frame != null)
        {
            throw new InvalidOperationException("End the frame before beginning the next.");
        }

        if (Device.IsLost || (Window != null && Window.IsMinimized))
        {
            return null;
        }

        try
        {
            if (Swapchain != null)
            {
                if (_resized)
                {
                    _resized = false;
                    Swapchain.Resize(Window!.Size.Width, Window.Size.Height);
                }

                target = Swapchain.AcquireNextTexture();
                if (target == null)
                {
                    TellSurfaceLost();
                    return null;
                }

                _toldSurfaceLost = false;
            }

            CommandList commands = _commands.Next();
            commands.Begin();
            _frame = commands;
            _target = target;
            return commands;
        }
        catch (GraphicsException) when (Device.IsLost)
        {
            // The device recorded and logged its loss; the frame that met it is not begun.
            target = null;
            return null;
        }
    }

    /// <summary>
    /// Ends the frame's command list, moves the back buffer to be shown, submits the list and shows the frame. A device lost on the
    /// way ends the frame without showing it and without an exception.
    /// </summary>
    public void EndFrame()
    {
        CommandList commands = GetFrame();
        if (_target != null)
        {
            commands.Barrier(_target, ResourceState.Present);
        }

        try
        {
            commands.End();
            if (_target != null)
            {
                Swapchain!.Present(commands);
            }
            else
            {
                Device.Submit(commands);
            }
        }
        catch (GraphicsException) when (Device.IsLost)
        {
            // The device recorded and logged its loss; the frame that met it is not shown.
        }
        finally
        {
            _frame = null;
            _target = null;
        }
    }

    /// <summary>
    /// Ends a frame whose recording threw: what it left open is closed and what was recorded is still submitted and shown, so the
    /// textures and buffers are in the states recorded for them and the next frame begins as any other.
    /// </summary>
    public void EndFailedFrame()
    {
        CommandList commands = GetFrame();
        commands.EndOpen();
        EndFrame();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Device.WaitIdle();
        Meshes.Dispose();
        Materials.Dispose();
        Textures.Dispose();
        _commands.Dispose();
        if (Swapchain != null)
        {
            Swapchain.Dispose();
        }

        Device.Dispose();
        if (Window != null)
        {
            Window.Dispose();
        }
    }

    private CommandList GetFrame()
    {
        if (_frame == null)
        {
            throw new InvalidOperationException("No frame was begun.");
        }

        return _frame;
    }

    /// <summary>Says once that the window's surface was lost, until a frame has a back buffer again.</summary>
    private void TellSurfaceLost()
    {
        if (_toldSurfaceLost || !Swapchain!.IsSurfaceLost)
        {
            return;
        }

        _toldSurfaceLost = true;
        _log.Write(LogLevel.Warning, "The window's surface was lost, so no frame is shown until it is made anew, which is tried each frame.");
    }

    private void ApplyWindowSettings()
    {
        if (_disposed)
        {
            return;
        }

        WindowSettings!.Apply(Window!);
    }

    private void ApplySettings()
    {
        if (_disposed || Swapchain == null)
        {
            return;
        }

        Swapchain.VSync = Settings.VSync.Boolean;
    }

    private void OnResized(WindowSize size)
    {
        _resized = true;
        if (Resized != null)
        {
            Resized(size);
        }
    }
}
