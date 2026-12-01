using FlickerVoid.Engine.Graphics.Commands;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Graphics.Pipelines;
using FlickerVoid.Engine.Graphics.Textures;
using FlickerVoid.Engine.Hosting;
using FlickerVoid.Engine.Platform.Input;
using FlickerVoid.Engine.Platform.Windowing;
using FlickerVoid.Engine.Ui.Drawing;
using FlickerVoid.Engine.Ui.Stages;

using Silk.NET.Maths;

namespace FlickerVoid.Engine.Ui.Xaml;

/// <summary>
/// The game's interface, XAML controls drawn by NoesisGUI over the scene each frame at the window's size, with the window's mouse and
/// the view's navigation handed to them; while the pointer is over a control it keeps the mouse's buttons from the game, and while a
/// text box has the focus, the keys. The shown stages of <see cref="Stages"/> are rendered in the same frame and drawn over the controls
/// at their views. Start <see cref="NoesisRuntime"/> first.
/// </summary>
public sealed class GameUi : IFrameOverlay, IPointerCapture, IKeyboardCapture
{
    private readonly IGameWindow _window;
    private readonly UiRenderer _renderer;

    public GameUi(IGraphicsDevice device, IGameWindow window, PixelFormat targetFormat, Noesis.FrameworkElement content)
    {
        _window = window;
        ShaderLibrary shaders = ShaderLibrary.ForEngine("Ui");
        _renderer = new UiRenderer(device, shaders, targetFormat);
        Vector2D<int> size = window.Size;
        View = new XamlView(content, Math.Max(size.X, 1), Math.Max(size.Y, 1));
        Surface = new XamlSurface(device, View);
    }

    public XamlView View { get; }

    public XamlSurface Surface { get; }

    /// <summary>The stages its controls show, drawn over them where their views are; null shows none.</summary>
    public StageSystem? Stages { get; set; }

    /// <summary>Whether the interface is drawn and given input.</summary>
    public bool Visible { get; set; } = true;

    public bool CapturesPointer => Visible && View.CapturesPointer;

    public bool CapturesKeyboard => Visible && View.CapturesKeyboard;

    public void Update(float deltaSeconds)
    {
        if (!Visible)
        {
            return;
        }

        Vector2D<int> size = _window.Size;
        if (size.X > 0 && size.Y > 0)
        {
            View.Resize(size.X, size.Y);
        }

        View.Update(_window.Input, deltaSeconds);
    }

    public void Draw(ICommandList commands, ITexture target)
    {
        if (!Visible)
        {
            return;
        }

        ITexture drawing = Surface.Draw(commands);
        _renderer.DrawLayer(commands, target, drawing, 0, 0);
        if (Stages is null)
        {
            return;
        }

        foreach (Stage stage in Stages.Stages)
        {
            if (stage.Draw(commands))
            {
                _renderer.DrawLayer(commands, target, stage.Texture!, stage.Area.X, stage.Area.Y);
            }
        }
    }

    public void Dispose()
    {
        _renderer.Dispose();
        Surface.Dispose();
        View.Dispose();
    }
}
