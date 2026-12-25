using System.Numerics;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Time;
using Straylight.Framework.Elements;
using Straylight.Framework.Painting;
using Straylight.Framework.Painting.Outlines;
using Straylight.Framework.UI.Screens;
using Straylight.Framework.UI.Stages;

namespace Straylight.Framework.UI.Drawing;

/// <summary>
/// The interface's pass over the main view: its drawing, made again only where it changed, laid over the frame. A screen that shows
/// nothing draws nothing. Timed on the GPU as UI.
/// </summary>
internal sealed class UIPass : IRenderPass
{
    /// <summary>The views drawn: the player's screen, or one tried in its place.</summary>
    public ViewScreen Screen;

    /// <summary>Where they lie on the target, in pixels.</summary>
    public int X;
    public int Y;
    public int Width;
    public int Height;

    /// <summary>The colour behind them; clear for the frame itself.</summary>
    public Vector4 Backdrop;

    private readonly GraphicsDevice _device;
    private readonly ResourceManager _resources;
    private readonly OutlineTable _outlines;
    private readonly StageList _stages;
    private readonly WorldScreens _screens;
    private readonly TextureOverlay _overlay;
    private PaintRenderer? _renderer;
    private PaintSurface? _surface;
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private bool _disposed;

    public UIPass(GraphicsManager graphics, ResourceManager resources, PixelFormat targetFormat, ViewScreen screen, OutlineTable outlines, StageList stages, WorldScreens screens)
    {
        _device = graphics.Device;
        _resources = resources;
        Screen = screen;
        _outlines = outlines;
        _stages = stages;
        _screens = screens;
        _overlay = new TextureOverlay(graphics.Device, graphics.Shaders, targetFormat);
    }

    public string Name
    {
        get
        {
            return "UI";
        }
    }

    /// <summary>Frames all of the views were drawn again in.</summary>
    public int Redrawn { get; private set; }

    /// <summary>The time on the CPU of the last drawing of all of the views.</summary>
    public double DrawMilliseconds { get; private set; }

    /// <summary>Frames the pass laid the interface over the frame in.</summary>
    public int Drawn { get; private set; }

    /// <summary>The interface's last drawing, or null before the first.</summary>
    public GpuTexture? Texture
    {
        get
        {
            if (_surface == null)
            {
                return null;
            }

            return _surface.Texture;
        }
    }

    /// <summary>
    /// Makes the pipeline that draws the interface as its first view comes, hidden or not: a game with none never waits for it. Then
    /// draws the screens in the world, which the passes to come show.
    /// </summary>
    public void Prepare(RenderContext context)
    {
        if (Screen.Views.Count > 0)
        {
            EnsureRenderer();
        }

        DrawScreens(context);
    }

    /// <summary>Draws the screens in the world again where they look different, for the view whose frame it is.</summary>
    public void DrawScreens(RenderContext context)
    {
        if (_screens.Count == 0)
        {
            return;
        }

        EnsureRenderer();
        context.Commands.BeginTimer("World screens");
        _screens.Draw(context.Commands, _renderer!, context.FrameSlot);
        context.Commands.EndTimer();
    }

    public void Execute(RenderContext context)
    {
        if (Backdrop.W > 0)
        {
            context.Commands.Barrier(context.ColorTarget, ResourceState.RenderTarget);
            _target[0] = new ColorTarget(context.ColorTarget, LoadAction.Load);
            context.Commands.BeginRendering(_target);
            context.Commands.ClearColor(X, Y, Width, Height, Backdrop);
            context.Commands.EndRendering();
        }

        if (_surface == null || Screen.List.ShapeCount == 0)
        {
            return;
        }

        CommandList commands = context.Commands;
        commands.BeginTimer("UI");
        _stages.Prepare(commands);
        long start = TimeManager.GetTimestamp();
        GpuTexture drawing = _surface.Draw(commands, Width, Height, Screen.List, Screen.Live, context.FrameSlot);
        if (_surface.Redrew)
        {
            Redrawn++;
            DrawMilliseconds = TimeManager.GetMilliseconds(start, TimeManager.GetTimestamp());
        }

        _overlay.Draw(commands, context.ColorTarget, drawing, X, Y);
        Drawn++;
        commands.EndTimer();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_surface != null)
        {
            _surface.Dispose();
            _renderer!.Dispose();
        }

        _overlay.Dispose();
    }

    private void EnsureRenderer()
    {
        if (_surface != null)
        {
            return;
        }

        ShaderLibrary shaders = new ShaderLibrary(_resources, PaintRenderer.ContentFolder);
        _renderer = new PaintRenderer(_device, shaders, _outlines);
        _surface = new PaintSurface(_renderer, "Interface");
    }
}
