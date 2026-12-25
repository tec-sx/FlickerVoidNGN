using System.Numerics;
using System.Text;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Menus;
using Straylight.Kits.Interface.Hud;

namespace Straylight.Kits.Interface.Tests;

/// <summary>
/// A playing game with an interface and no window, its screen 1280 by 720, the Interface kit alone and a module of the test's that
/// pushes a page (NOTES, a <see cref="FakePage"/>) into the hub and a part (a <see cref="FakePart"/>) into the HUD's action bar, with
/// their templates. Its map binds the hub to Tab, Back to Escape (read in a talk context too), Accept to Enter, the pages to R and F. Disposing it fails the test
/// on any warning or error logged (NoesisGUI logs a binding to a missing property and a missing resource).
/// </summary>
public sealed class InterfaceKitTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;
    public static readonly LocalizedText NotesPage = new LocalizedText("Tests.Page.Notes", "NOTES", "The test's page.");
    public static readonly LocalizedText SectionTitle = new LocalizedText("Tests.Section.Letters", "LETTERS", "A test section with parts.");
    public static readonly LocalizedText PartTitle = new LocalizedText("Tests.Part.Sent", "SENT", "A test part.");

    public const string Map = """
        {
          "actions": [
            { "id": "Input.Hub", "bindings": [ { "key": "Tab" } ] },
            { "id": "Input.Back", "bindings": [ { "key": "Escape" } ] },
            { "id": "Input.Accept", "bindings": [ { "key": "Enter" } ] },
            { "id": "Input.Navigate", "bindings": [
              { "key": "Up", "value": [0, 1] }, { "key": "Left", "value": [-1, 0] }, { "key": "Down", "value": [0, -1] }, { "key": "Right", "value": [1, 0] } ] },
            { "id": "Input.NextPage", "bindings": [ { "key": "R" } ] },
            { "id": "Input.PreviousPage", "bindings": [ { "key": "F" } ] },
            { "id": "Input.Section.1", "bindings": [ { "key": "Number1" } ] },
            { "id": "Input.Section.2", "bindings": [ { "key": "Number2" } ] },
            { "id": "Input.Section.3", "bindings": [ { "key": "Number3" } ] }
          ],
          "contexts": [
            { "id": "Input.Context.World", "actions": [ "Input.Hub", "Input.Back" ] },
            { "id": "Input.Context.Menu", "actions": [ "Input.Back", "Input.Accept", "Input.Navigate", "Input.NextPage", "Input.PreviousPage", "Input.Section.1", "Input.Section.2", "Input.Section.3" ] },
            { "id": "Input.Context.Talk", "actions": [ "Input.Back" ] }
          ],
          "world": "Input.Context.World"
        }
        """;

    private bool _showTitle;
    private Game? _game;
    private InterfaceKit? _kit;
    private string[] _columns = System.Array.Empty<string>();

    private readonly PageModule _module = new PageModule();

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public FakePage Page
    {
        get
        {
            return _module.Page;
        }
    }

    public FakePart Part
    {
        get
        {
            return _module.Part;
        }
    }

    /// <summary>The hub's NOTES page.</summary>
    public MenuNode PageNode
    {
        get
        {
            return _module.Node!;
        }
    }

    public InterfaceKit Kit
    {
        get
        {
            return _kit!;
        }
    }

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    /// <summary>The title's menu shows as the game starts.</summary>
    public static readonly LocalizedText JournalPage = new LocalizedText("Tests.Page.Journal", "JOURNAL", "The test's page of sections.");

    /// <summary>The hub without the kit's GAME page, and a second page of the game's made of two sections.</summary>
    public InterfaceKitTestsBuilder WithoutGamePage()
    {
        _module.LeavesOutGame = true;
        return this;
    }

    /// <summary>The page of sections, with <see cref="WithoutGamePage"/>.</summary>
    public MenuNode? JournalNode
    {
        get
        {
            return _module.Journal;
        }
    }

    /// <summary>KEY BINDINGS has a column for each of the actions, titled by its id.</summary>
    public InterfaceKitTestsBuilder WithColumns(params string[] actions)
    {
        _columns = actions;
        return this;
    }

    public InterfaceKitTestsBuilder WithTitle()
    {
        _showTitle = true;
        return this;
    }

    public Game Build()
    {
        string scene = "{ \"entities\": [ { \"id\": \"00000000000000a1\", \"name\": \"Ada\", \"transform\": { \"position\": [0, 0, 0] } } ] }";
        Files.Add("Start.slscene", scene);
        Files.Add("Input/Controls.slinput", Map);
        _kit = new InterfaceKit();
        foreach (string action in _columns)
        {
            _kit.BindingLayout.AddGroup(new LocalizedText("Tests." + action, action, null), new string[] { action });
        }

        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Version = "0.1";
        if (_showTitle)
        {
            options.Engine.RunSettings = new string[] { InterfaceKit.TitleVariable + "=true" };
        }

        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.Interface = true;
        options.InputMap = "Input/Controls.slinput";
        options.Seed = 5;
        _module.Kit = _kit;
        options.Modules = new GameModule[] { _kit, _module };
        options.StartScene = "Start.slscene";
        _game = Game.Create(options);
        _game.UI!.LayoutSize = new Vector2(1280, 720);
        return _game;
    }

    /// <summary>The content of the page the hub shows.</summary>
    public T Shown<T>()
        where T : MenuContent
    {
        MenuContent? content = Kit.HubMenu!.Menu.Current.Content;
        T? shown = content as T;
        shown.Should().NotBeNull("the hub shows a " + typeof(T).Name);
        return shown!;
    }

    /// <summary>The texts drawn in the view, one a line.</summary>
    public static string Drawn(Noesis.Visual visual)
    {
        StringBuilder drawn = new StringBuilder();
        AddDrawn(visual, drawn);
        return drawn.ToString();
    }

    private static void AddDrawn(Noesis.Visual visual, StringBuilder drawn)
    {
        Noesis.TextBlock? text = visual as Noesis.TextBlock;
        if (text is not null)
        {
            drawn.Append(text.Text);
            drawn.Append('\n');
        }

        int count = Noesis.VisualTreeHelper.GetChildrenCount(visual);
        for (int i = 0; i < count; i++)
        {
            AddDrawn((Noesis.Visual)Noesis.VisualTreeHelper.GetChild(visual, i), drawn);
        }
    }

    public void Frame()
    {
        _game!.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
        _game.RunFrame();
    }

    public void Run(float seconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            Frame();
        }
    }

    /// <summary>Presses the key for a frame and lets it go the next.</summary>
    public void Tap(Key key)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.KeyDown(key));
        Frame();
        _game.Engine.Input!.Events.Add(InputEvent.KeyUp(key));
        Frame();
    }

    public string Warnings()
    {
        _game!.Engine.Log.Flush();
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Warning)
            {
                text.Append(Output.GetText(i));
                text.Append('\n');
            }
        }

        return text.ToString();
    }

    public void Dispose()
    {
        string warnings = string.Empty;
        if (_game is not null)
        {
            warnings = Warnings();
            _game.Dispose();
        }

        if (warnings.Length > 0)
        {
            Assert.Fail("Something was logged: " + warnings);
        }
    }

    /// <summary>The test's game code: a page and a HUD part pushed into the kit's shell, their templates (Templates.xaml) from this assembly.</summary>
    private sealed class PageModule : GameModule
    {
        public InterfaceKit Kit = null!;
        public MenuNode? Node;
        public MenuNode? Journal;
        public bool LeavesOutGame;

        public FakePage Page { get; } = new FakePage();

        public FakePart Part { get; } = new FakePart();

        public override string Name
        {
            get
            {
                return "Pages";
            }
        }

        /// <summary>Gives the headless game the variables of a window, a renderer and a mixer, which it lacks, for the settings' rows.</summary>
        public override void Load(Game game)
        {
            ConfigurationManager configuration = game.Engine.Configuration;
            if (configuration.FindVariable("window.Mode") is null)
            {
                ConfigVariable mode = ConfigVariable.CreateChoice("window.Mode", "The test window's mode.", WindowMode.Windowed, false);
                configuration.Add(mode);
            }

            if (configuration.FindVariable("r.VSync") is null)
            {
                ConfigVariable vSync = ConfigVariable.CreateBoolean("r.VSync", "The test renderer's v-sync.", true, false);
                configuration.Add(vSync);
            }

            if (configuration.FindVariable("r.AntiAliasing") is null)
            {
                ConfigVariable antiAliasing = ConfigVariable.CreateChoice("r.AntiAliasing", "The test renderer's anti-aliasing.", AntiAliasing.DlssQuality, false);
                configuration.Add(antiAliasing);
            }

            if (configuration.FindVariable("audio.Master") is null)
            {
                ConfigVariable master = ConfigVariable.CreateNumber("audio.Master", "The test mixer's volume.", 1, false);
                configuration.Add(master);
            }
        }

        public override void Start(Game game)
        {
            game.UI!.Views.AddSource(typeof(PageModule).Assembly, null);
            Kit.AddTemplates("Tests/Templates.xaml");
            Kit.SetHudPart(HudPartType.Bottom, Part);
            Node = Kit.AddHubPage(NotesPage, Page);
            if (LeavesOutGame)
            {
                Kit.HasGamePage = false;
                MenuNode[] sections = new MenuNode[2];
                sections[0] = new MenuNode(NotesPage, new FakePage(), Array.Empty<MenuNode>());
                MenuNode[] parts = new MenuNode[2];
                parts[0] = new MenuNode(NotesPage, new FakePage(), Array.Empty<MenuNode>());
                parts[1] = new MenuNode(PartTitle, new FakePage(), Array.Empty<MenuNode>());
                sections[1] = new MenuNode(SectionTitle, null, parts);
                Journal = Kit.AddHubPage(JournalPage, sections);
            }
        }
    }
}
