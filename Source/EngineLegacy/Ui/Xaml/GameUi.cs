using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Hosting;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Platform.Windowing;
using FlickerVoid.EngineLegacy.Ui.Drawing;
using FlickerVoid.EngineLegacy.Ui.Stages;

using Silk.NET.Maths;

namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>
/// The game's interface, XAML controls drawn by NoesisGUI over the scene each frame at the window's size, with the window's mouse and
/// the view's navigation handed to them; while the pointer is over a control it keeps the mouse's buttons from the game, and while a
/// text box has the focus, the keys. The shown stages of <see cref="Stages"/> are rendered in the same frame and drawn over the controls
/// at their views. The GPU times its drawing as Interface and the stages' as Stages, inside the timer open around it, and the XAML
/// files saved in development are made again before each update (<see cref="AssemblyResources.ReloadSaved"/>). Start
/// <see cref="NoesisRuntime"/> first.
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
        AssemblyResources.ReloadSaved();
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

        commands.BeginTimer("Interface");
        ITexture drawing = Surface.Draw(commands);
        _renderer.DrawLayer(commands, target, drawing, 0, 0);
        commands.EndTimer();
        if (Stages is not null)
        {
            DrawStages(commands, target, Stages);
        }
    }

    public void Dispose()
    {
        _renderer.Dispose();
        Surface.Dispose();
        View.Dispose();
    }

    /// <summary>Renders the shown stages and draws each over the controls at its view, timed apart from them.</summary>
    private void DrawStages(ICommandList commands, ITexture target, StageSystem stages)
    {
        commands.BeginTimer("Stages");
        foreach (Stage stage in stages.Stages)
        {
            if (stage.Draw(commands))
            {
                _renderer.DrawLayer(commands, target, stage.Texture!, stage.Area.X, stage.Area.Y);
            }
        }

        commands.EndTimer();
    }
}
