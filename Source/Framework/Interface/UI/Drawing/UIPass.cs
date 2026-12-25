using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Time;
using Straylight.Framework.UI.Stages;

namespace Straylight.Framework.UI.Drawing;

/// <summary>
/// The interface's pass over the main view: its drawing, made again only when it changed, laid over the frame, then the pictures of
/// the stages drawn this frame at their places. A screen with no visible layers draws nothing. Timed on the GPU as UI.
/// </summary>
internal sealed class UIPass : IRenderPass
{
    private readonly UIScreen _screen;
    private readonly UISurface _surface;
    private readonly TextureOverlay _overlay;
    private readonly StageList _stages;
    private bool _disposed;

    public UIPass(GraphicsDevice device, ShaderLibrary shaders, PixelFormat targetFormat, UIScreen screen, StageList stages)
    {
        _screen = screen;
        _stages = stages;
        _surface = new UISurface(device, screen.View);
        _overlay = new TextureOverlay(device, shaders, targetFormat);
    }

    public string Name
    {
        get
        {
            return "UI";
        }
    }

    /// <summary>Frames the views were drawn again in.</summary>
    public int Redrawn { get; private set; }

    /// <summary>The time on the CPU of the last drawing of the views.</summary>
    public double DrawMilliseconds { get; private set; }

    /// <summary>Frames the pass laid the interface over the frame in.</summary>
    public int Drawn { get; private set; }

    /// <summary>The interface's last drawing, or null before the first.</summary>
    public GpuTexture? Texture
    {
        get
        {
            return _surface.Texture;
        }
    }

    /// <summary>Whether the interface's pipelines are made.</summary>
    public bool IsWarm
    {
        get
        {
            return _surface.IsWarm;
        }
    }

    /// <summary>Makes the interface's pipelines as its first layer comes, hidden or not: a game with none never waits for them.</summary>
    public void Prepare(RenderContext context)
    {
        if (!_surface.IsWarm && _screen.Root.Children.Count > 0)
        {
            _surface.WarmUp();
        }
    }

    public void Execute(RenderContext context)
    {
        if (!_screen.HasVisibleLayers)
        {
            return;
        }

        CommandList commands = context.Commands;
        commands.BeginTimer("UI");
        long start = TimeManager.GetTimestamp();
        GpuTexture drawing = _surface.Draw(commands, _screen.Width, _screen.Height);
        if (_surface.Redrew)
        {
            Redrawn++;
            DrawMilliseconds = TimeManager.GetMilliseconds(start, TimeManager.GetTimestamp());
        }

        _overlay.Draw(commands, context.ColorTarget, drawing, 0, 0);
        _stages.Draw(commands, context.ColorTarget, _overlay);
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
        _overlay.Dispose();
        _surface.Dispose();
    }
}
