using System;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Framework.Interface.UI.Drawing;

/// <summary>
/// The interface's pass over the main view: its drawing, made again only when it changed, laid over the frame. A screen with no layers
/// draws nothing. Timed on the GPU as UI.
/// </summary>
internal sealed class UIPass : IRenderPass
{
    private readonly UIScreen _screen;
    private readonly UISurface _surface;
    private readonly TextureOverlay _overlay;
    private bool _disposed;

    public UIPass(GraphicsDevice device, ShaderLibrary shaders, PixelFormat targetFormat, UIScreen screen)
    {
        _screen = screen;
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

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        if (!_screen.HasVisibleLayers)
        {
            return;
        }

        CommandList commands = context.Commands;
        commands.BeginTimer("UI");
        GpuTexture drawing = _surface.Draw(commands, _screen.Width, _screen.Height);
        if (_surface.Redrew)
        {
            Redrawn++;
        }

        _overlay.Draw(commands, context.ColorTarget, drawing, 0, 0);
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
