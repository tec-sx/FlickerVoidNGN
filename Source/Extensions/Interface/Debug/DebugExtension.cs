using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework;
using Straylight.Framework.Graphics;

namespace Straylight.Extensions.Debug;

/// <summary>
/// The debug page, as a Framework extension a game lists among its modules in development and leaves out of a release: Dear
/// ImGui panels over the main view, shown and hidden by F1, with the frame's rows, each manager's numbers, what the modules tell, and the game's
/// own panels (<see cref="DebugWindow"/>) added to <see cref="Page"/>. It is drawn at the main view's size, the window's or, with
/// none, its target's; with no graphics it is not built.
/// </summary>
public sealed class DebugExtension : GameModule
{
    /// <summary>Where the content build puts the extension's shaders.</summary>
    public const string Folder = "Extensions/Debug";

    /// <summary>Whether the page is shown from the start.</summary>
    public const string PageVariable = "debug.Page";

    private DebugInterface? _page;
    private DebugSystem? _system;
    private DebugPass? _pass;

    public override string Name
    {
        get
        {
            return "Debug";
        }
    }

    /// <summary>The page; null before the extension is loaded.</summary>
    public DebugInterface? Page
    {
        get
        {
            return _page;
        }
    }

    /// <summary>The pass drawing the page over the main view; null without one.</summary>
    internal DebugPass? Pass
    {
        get
        {
            return _pass;
        }
    }

    public override void Load(Game game)
    {
        ConfigVariable shown = ConfigVariable.CreateBoolean(PageVariable, "Shows the debug page as the game starts; F1 shows and hides it all the same.", false);
        game.Engine.Configuration.Add(shown);
        _page = new DebugInterface();
        _page.Visible = shown.Boolean;
        _page.Add(new FrameWindow(game, _page));
        _page.Add(new MemoryWindow(game.Engine));
        _page.Add(new WorldWindow(game));
        _page.Add(new AnimationWindow(game.Animation));
        if (game.Graphics is not null)
        {
            _page.Add(new PictureWindow(game.Graphics, game.Direction));
        }

        if (game.Audio is not null)
        {
            _page.Add(new SoundWindow(game.Audio));
        }

        if (game.UI is not null)
        {
            _page.Add(new InterfaceWindow(game.UI));
        }

        LinesWindow? lines = null;
        if (game.Input is not null)
        {
            lines = new LinesWindow(game, game.Input);
            _page.Add(lines);
            _page.Add(new InputWindow(game.Input, game.Tags));
        }

        _page.Add(new ModulesWindow(game));
        _system = new DebugSystem(game, _page, lines);
        game.Frame.Add(FramePhaseType.Settled, _system);
        RenderManager? render = game.Graphics;
        GraphicsManager? graphics = game.Engine.Graphics;
        if (render is not null && graphics is not null)
        {
            ShaderLibrary shaders = new ShaderLibrary(game.Engine.Resources, Folder);
            _pass = new DebugPass(graphics.Device, shaders, render.MainView.Renderer.ColorFormat, _page);
            render.AddOverlay(_pass);
        }
    }

    /// <summary>The page leaves the frame; its pass goes with the main view, which disposes it.</summary>
    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
            game.Lines.On = false;
            _system = null;
        }

        if (_page is not null)
        {
            _page.Dispose();
            _page = null;
        }
    }
}
