using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Framework;
using Straylight.Framework.Input;

namespace Straylight.Extensions.Debug;

/// <summary>
/// Builds the debug page's frame once the frame has settled, by real seconds, paused or not, and tells the actions whether it took
/// the mouse or the keys, as they change, so the next frame's actions read none it took.
/// </summary>
public sealed class DebugSystem : GameSystem
{
    private readonly Game _game;
    private readonly DebugInterface _page;
    private readonly LinesWindow? _lines;
    private bool _toldMouse;
    private bool _toldKeyboard;

    public DebugSystem(Game game, DebugInterface page, LinesWindow? lines)
        : base("debug")
    {
        _game = game;
        _page = page;
        _lines = lines;
        RunsWhilePaused = true;
        RunsWhileEditing = true;
    }

    public override void Update(in FrameTime time)
    {
        int width = 0;
        int height = 0;
        GraphicsManager? graphics = _game.Engine.Graphics;
        if (graphics is not null && graphics.Window is not null)
        {
            WindowSize size = graphics.Window.Size;
            width = size.Width;
            height = size.Height;
        }
        else if (_game.Graphics is not null && _game.Graphics.MainView.Target is not null)
        {
            TextureDescription target = _game.Graphics.MainView.Target.Description;
            width = target.Width;
            height = target.Height;
        }

        _page.Update(time.UnscaledSeconds, width, height, _game.Engine.Input);
        _game.Lines.On = _lines is not null && _lines.IsOpen && _page.Visible;
        ActionManager? actions = _game.Input;
        if (actions is null)
        {
            return;
        }

        if (_page.WantsMouse != _toldMouse)
        {
            actions.Pointer.TellOver(_page.WantsMouse);
            _toldMouse = _page.WantsMouse;
        }

        if (_page.WantsKeyboard != _toldKeyboard)
        {
            actions.CaptureKeyboard(_page.WantsKeyboard);
            _toldKeyboard = _page.WantsKeyboard;
        }
    }
}
