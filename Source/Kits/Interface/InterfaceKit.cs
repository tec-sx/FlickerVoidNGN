using System;
using System.Collections.Generic;
using System.Reflection;
using Straylight.Framework;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Texts;
using Straylight.Kits.Interface.Hud;
using Straylight.Kits.Interface.Menus;
using Straylight.Kits.Interface.Saves;
using Straylight.Kits.Interface.Settings;
using Straylight.Kits.Interface.Title;

namespace Straylight.Kits.Interface;

/// <summary>
/// The interface kit, the shell a game pushes its pages into: the theme, the HUD's frame (a strip at the top, a panel at the top right
/// over the latest notes, the action bar at the bottom, each filled by the game: <see cref="SetHudPart"/>), the hub (its GAME page
/// and up to two pages of the game's, <see cref="AddHubPage"/>, that slide as they turn) opened by <c>Input.Hub</c> or
/// <c>Input.Back</c>, and the title's menu. The game adds the templates of its view models (<see cref="AddTemplates"/>). It knows no
/// gameplay kit. A game with no interface gets none of it.
/// </summary>
public sealed class InterfaceKit : GameModule
{
    public const string HubAction = "Input.Hub";
    public const string BackAction = "Input.Back";
    public const string AcceptAction = "Input.Accept";
    public const string NavigateAction = "Input.Navigate";
    public const string NextPageAction = "Input.NextPage";
    public const string PreviousPageAction = "Input.PreviousPage";

    /// <summary>The action that puts the key binding in focus back to the game's, in KEY BINDINGS.</summary>
    public const string DefaultAction = "Input.Default";

    /// <summary>The actions that choose a page's first, second and third section: <c>Input.Section.1</c> to <c>.3</c>.</summary>
    public static readonly string[] SectionActions = new string[] { "Input.Section.1", "Input.Section.2", "Input.Section.3" };
    public const string MenuContext = "Input.Context.Menu";
    public const string PauseReason = "Pause.Menu";

    private readonly bool _showTitle;
    private readonly string _version;
    private readonly List<MenuNode> _pages = new List<MenuNode>();
    private Game? _game;
    private InterfaceSystem? _system;
    private MenuShell? _hub;
    private MenuShell? _title;
    private MenuShell? _pause;
    private SavesContent? _load;
    private SavesContent? _save;
    private TitleAction? _continue;
    private FlowContent? _pauseFlow;
    private readonly SaveInfo[] _newest = new SaveInfo[1];
    private readonly BindingLayout _bindingLayout = new BindingLayout();
    private SettingsParts? _settings;
    private MenuNode? _gamePage;
    private MenuNode? _hubKeyPage;
    private FlowContent? _flow;
    private HudShell? _hud;
    private View? _hudView;
    private Tag _hubAction;
    private Tag _backAction;

    /// <summary>The parts of the SETTINGS page the title's menu and the pause menu share; made as the kit starts.</summary>
    public SettingsParts? Settings
    {
        get
        {
            return _settings;
        }
    }

    /// <summary>
    /// How KEY BINDINGS is laid out, set before the kit starts: the game's columns and names for actions. With no column there is one
    /// for each of the input map's first three contexts.
    /// </summary>
    public BindingLayout BindingLayout
    {
        get
        {
            return _bindingLayout;
        }
    }

    /// <summary>A kit that shows the title's menu as the game starts, or not, with the game's version under it.</summary>
    public InterfaceKit(bool showTitle, string version)
    {
        _showTitle = showTitle;
        _version = version;
    }

    public InterfaceKit()
        : this(false, string.Empty)
    {
    }

    public override string Name
    {
        get
        {
            return "Interface";
        }
    }

    /// <summary>The HUD's frame; null in a game with no interface.</summary>
    public HudShell? Hud
    {
        get
        {
            return _hud;
        }
    }

    public View? HudView
    {
        get
        {
            return _hudView;
        }
    }

    /// <summary>The hub's menu; null in a game with no interface, and until the hub first opens.</summary>
    public MenuShell? HubMenu
    {
        get
        {
            return _hub;
        }
    }

    /// <summary>
    /// The GAME page's content, whose card of what is going on now the game fills: the hub's, or the pause menu's with no GAME page in
    /// the hub; null in a game with no interface.
    /// </summary>
    public FlowContent? GameFlow
    {
        get
        {
            if (!HasGamePage)
            {
                return _pauseFlow;
            }

            return _flow;
        }
    }

    /// <summary>The page <c>Input.Hub</c> opens the hub at; the first page unless set.</summary>
    public MenuNode? HubKeyPage
    {
        get
        {
            if (_hubKeyPage is null && _pages.Count > 0)
            {
                return _pages[0];
            }

            return _hubKeyPage;
        }

        set
        {
            _hubKeyPage = value;
        }
    }

    public MenuShell? TitleMenu
    {
        get
        {
            return _title;
        }
    }

    /// <summary>The pause menu Back opens over a game whose hub has no GAME page; made as it first opens.</summary>
    public MenuShell? PauseMenu
    {
        get
        {
            return _pause;
        }
    }

    /// <summary>The scene Main menu on the pause menu goes back to, under the title; empty stays in the scene played.</summary>
    public string TitleScene { get; set; } = string.Empty;

    /// <summary>The scene New game travels to, the saved state put back to a new game's first; none plays on in the scene shown.</summary>
    public string NewGameScene { get; set; } = string.Empty;

    /// <summary>Whether the title's menu shows.</summary>
    public bool IsOnTitle
    {
        get
        {
            return _title is not null && _title.Menu.IsOpen;
        }
    }

    public override void Load(Game game)
    {
        _game = game;
        _hubAction = game.Tags.Declare(HubAction);
        _backAction = game.Tags.Declare(BackAction);
        game.Tags.Declare(AcceptAction);
        game.Tags.Declare(NavigateAction);
        game.Tags.Declare(NextPageAction);
        game.Tags.Declare(PreviousPageAction);
        game.Tags.Declare(DefaultAction);
        for (int i = 0; i < SectionActions.Length; i++)
        {
            game.Tags.Declare(SectionActions[i]);
        }

        game.Tags.Declare(MenuContext);
        game.Tags.Declare(PauseReason);
    }

    public override void Start(Game game)
    {
        UIManager? ui = game.UI;
        if (ui is null)
        {
            return;
        }

        Assembly assembly = typeof(InterfaceKit).Assembly;
        string? folder = ViewLibrary.FindSourceFolder(assembly);
        ui.Views.AddSource(assembly, folder);
        ui.Views.SetTheme("Themes/GameTheme.xaml");
        SetActions(game, ui.Menus.Actions);
        _hud = new HudShell(ui.Hud.Notes);
        string hubKey = string.Empty;
        if (game.Input is not null)
        {
            hubKey = game.Input.Hints.Get(_hubAction);
        }

        _hud.HubHint.Show(hubKey, game.Texts.Get(in InterfaceTexts.Hub));
        _hudView = ui.Views.Load("Hud/HudView.xaml", _hud);
        ui.Layers.Add(_hudView, LayerStack.HudOrder);
        TextManager texts = game.Texts;
        TitleAction[] actions = new TitleAction[2];
        actions[0] = new TitleAction("01", texts.Get(in InterfaceTexts.Resume), texts.Get(in InterfaceTexts.ResumeLine), new UICommand(CloseHub));
        actions[1] = new TitleAction("02", texts.Get(in InterfaceTexts.Quit), texts.Get(in InterfaceTexts.QuitLine), new UICommand(AskQuit));
        FlowLabels labels = MakeFlowLabels(texts);
        _flow = new FlowContent(game, actions, labels, false, _version);
        _gamePage = new MenuNode(InterfaceTexts.GamePage, _flow, Array.Empty<MenuNode>());
        _pages.Add(_gamePage);
        _load = new SavesContent(game, this, false);
        _save = new SavesContent(game, this, true);
        _settings = new SettingsParts(game, _bindingLayout);
        _title = MakeTitle(game, ui);
        _pause = MakePause(game, ui);
        _system = new InterfaceSystem(this, game);
        game.Frame.Add(FramePhaseType.Interface, _system);
        if (_showTitle)
        {
            ShowTitle();
        }
    }

    /// <summary>
    /// Whether the hub has the kit's GAME page first (Resume, Quit, where the player is), as it does unless the game leaves it out
    /// for a pause menu of its own, before the hub first opens.
    /// </summary>
    public bool HasGamePage
    {
        get
        {
            return _gamePage is not null && _pages.Contains(_gamePage);
        }

        set
        {
            if (_hub is not null)
            {
                throw new InvalidOperationException("The hub is made: its pages are set before it first opens.");
            }

            if (_gamePage is null || value == HasGamePage)
            {
                return;
            }

            if (value)
            {
                _pages.Insert(0, _gamePage);
            }
            else
            {
                _pages.Remove(_gamePage);
            }
        }
    }

    /// <summary>Adds a page of the game's made of sections (a rail of up to three tabs, each a page of its own or of tabs again).</summary>
    public MenuNode AddHubPage(LocalizedText title, MenuNode[] sections)
    {
        MenuNode page = new MenuNode(title, null, sections);
        AddPage(page);
        return page;
    }

    /// <summary>
    /// Adds a page of the game's to the hub, after GAME and those added before; a hub holds three pages at most, as the player sees
    /// three of anything at most. Pages are added before the hub first opens. Returns the page, to open the hub at it.
    /// </summary>
    public MenuNode AddHubPage(LocalizedText title, MenuContent content)
    {
        MenuNode page = new MenuNode(title, content, Array.Empty<MenuNode>());
        AddPage(page);
        return page;
    }

    private void AddPage(MenuNode page)
    {
        if (_hub is not null)
        {
            throw new InvalidOperationException("The hub is made: pages are added before it first opens.");
        }

        if (_pages.Count >= MenuNode.MaxChildren)
        {
            throw new InvalidOperationException("The hub holds " + MenuNode.MaxChildren.ToString(System.Globalization.CultureInfo.InvariantCulture) + " pages at most.");
        }

        _pages.Add(page);
    }

    /// <summary>Adds the game's templates for the view models it pushes into the HUD and the hub: a resource dictionary of its views.</summary>
    public void AddTemplates(string path)
    {
        if (_game is null || _game.UI is null)
        {
            return;
        }

        _game.UI.Views.AddResources(path);
    }

    /// <summary>Puts the game's view model in a place of the HUD's frame, shown by its template; null empties the place.</summary>
    public void SetHudPart(HudPartType part, object? model)
    {
        if (_hud is not null)
        {
            _hud.Set(part, model);
        }
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }

    /// <summary>Opens the hub at its first page (GAME unless left out), the game held paused.</summary>
    public void OpenHub()
    {
        if (_pages.Count > 0)
        {
            OpenHubAt(_pages[0]);
        }
    }

    /// <summary>Shows the title's menu, which Back does not close, at its GAME page.</summary>
    public void ShowTitle()
    {
        if (_title is null || _game is null || _game.UI is null)
        {
            return;
        }

        if (_continue is not null)
        {
            int saves = _game.Saves.List(_newest);
            _continue.TakeCommand.IsEnabled = saves > 0;
        }

        _title.Menu.Go(_title.Menu.Root.Children[0]);
        _game.UI.Menus.Open(_title.Menu);
    }

    /// <summary>Opens the pause menu over the game at its GAME page, the game held paused, as Back does with no GAME page in the hub.</summary>
    public void OpenPauseMenu()
    {
        if (_game is null || _game.UI is null)
        {
            return;
        }

        if (_pause is null)
        {
            _pause = MakePause(_game, _game.UI);
        }

        _pause.Menu.Go(_pause.Menu.Root.Children[0]);
        if (!_pause.Menu.IsOpen)
        {
            _game.UI.Menus.Open(_pause.Menu);
        }
    }

    /// <summary>What Back opens over the world: the hub's GAME page, or the pause menu when the hub has none.</summary>
    public void OpenBackMenu()
    {
        if (HasGamePage)
        {
            OpenHub();
            return;
        }

        OpenPauseMenu();
    }

    /// <summary>Loads the save, laid back at the frame's end, and closes the main menu it was chosen on.</summary>
    public void LoadSave(string slot)
    {
        if (_game is null || _game.UI is null)
        {
            return;
        }

        string problem;
        if (!_game.Saves.Load(slot, out problem))
        {
            return;
        }

        CloseMainMenus();
    }

    internal Tag HubInput
    {
        get
        {
            return _hubAction;
        }
    }

    internal Tag BackInput
    {
        get
        {
            return _backAction;
        }
    }

    /// <summary>Opens the hub at one of its pages, the game held paused; the hub is made as it first opens.</summary>
    public void OpenHubAt(MenuNode? page)
    {
        if (_game is null || _game.UI is null || page is null)
        {
            return;
        }

        if (_hub is null)
        {
            _hub = MakeHub(_game, _game.UI);
        }

        _hub.Menu.Go(page);
        if (!_hub.Menu.IsOpen)
        {
            _game.UI.Menus.Open(_hub.Menu);
        }
    }

    private static void SetActions(Game game, MenuActions actions)
    {
        actions.Back = game.Tags.Get(BackAction);
        actions.Accept = game.Tags.Get(AcceptAction);
        actions.Navigate = game.Tags.Get(NavigateAction);
        actions.NextPage = game.Tags.Get(NextPageAction);
        actions.PreviousPage = game.Tags.Get(PreviousPageAction);
        for (int i = 0; i < SectionActions.Length; i++)
        {
            actions.Sections[i] = game.Tags.Get(SectionActions[i]);
        }
    }

    private MenuShell MakeHub(Game game, UIManager ui)
    {
        TextManager texts = game.Texts;
        MenuNode[] pages = _pages.ToArray();
        MenuNode root = new MenuNode(InterfaceTexts.HubRoot, null, pages);
        AnswerTexts answers = new AnswerTexts(texts.Get(in InterfaceTexts.Yes), texts.Get(in InterfaceTexts.No));
        MenuShell shell = MenuShell.Create(ui, root, texts.Get(in InterfaceTexts.Paused), answers);
        shell.Menu.InputContext = game.Tags.Get(MenuContext);
        shell.Menu.PauseReason = game.Tags.Get(PauseReason);
        AddHints(game, shell);
        return shell;
    }

    private MenuShell MakeTitle(Game game, UIManager ui)
    {
        TextManager texts = game.Texts;
        TitleAction[] actions = new TitleAction[3];
        _continue = new TitleAction("01", texts.Get(in InterfaceTexts.Continue), texts.Get(in InterfaceTexts.ContinueLine), new UICommand(Continue));
        actions[0] = _continue;
        actions[1] = new TitleAction("02", texts.Get(in InterfaceTexts.NewGame), texts.Get(in InterfaceTexts.NewGameLine), new UICommand(StartGame));
        actions[2] = new TitleAction("03", texts.Get(in InterfaceTexts.Quit), texts.Get(in InterfaceTexts.QuitLine), new UICommand(Quit));
        FlowLabels labels = MakeFlowLabels(texts);
        FlowContent flow = new FlowContent(game, actions, labels, true, _version);
        MenuNode[] pages = new MenuNode[3];
        pages[0] = new MenuNode(InterfaceTexts.GamePage, flow, Array.Empty<MenuNode>());
        pages[1] = MakeSettingsPage();
        pages[2] = MakeSavesPage(false);
        MenuNode root = new MenuNode(InterfaceTexts.TitleRoot, null, pages);
        AnswerTexts answers = new AnswerTexts(texts.Get(in InterfaceTexts.Yes), texts.Get(in InterfaceTexts.No));
        MenuShell shell = MenuShell.Create(ui, root, string.Empty, answers);
        shell.Menu.InputContext = game.Tags.Get(MenuContext);
        shell.Menu.PauseReason = game.Tags.Get(PauseReason);
        shell.Menu.CanClose = false;
        shell.ShowsSplash = true;
        AddHints(game, shell);
        return shell;
    }

    private MenuShell MakePause(Game game, UIManager ui)
    {
        TextManager texts = game.Texts;
        TitleAction[] actions = new TitleAction[3];
        actions[0] = new TitleAction("01", texts.Get(in InterfaceTexts.Resume), texts.Get(in InterfaceTexts.ResumeLine), new UICommand(ClosePause));
        actions[1] = new TitleAction("02", texts.Get(in InterfaceTexts.MainMenu), texts.Get(in InterfaceTexts.MainMenuLine), new UICommand(AskMainMenu));
        actions[2] = new TitleAction("03", texts.Get(in InterfaceTexts.Quit), texts.Get(in InterfaceTexts.QuitLine), new UICommand(AskQuit));
        FlowLabels labels = MakeFlowLabels(texts);
        _pauseFlow = new FlowContent(game, actions, labels, false, _version);
        MenuNode[] pages = new MenuNode[3];
        pages[0] = new MenuNode(InterfaceTexts.GamePage, _pauseFlow, Array.Empty<MenuNode>());
        pages[1] = MakeSettingsPage();
        pages[2] = MakeSavesPage(true);
        MenuNode root = new MenuNode(InterfaceTexts.PauseRoot, null, pages);
        AnswerTexts answers = new AnswerTexts(texts.Get(in InterfaceTexts.Yes), texts.Get(in InterfaceTexts.No));
        MenuShell shell = MenuShell.Create(ui, root, texts.Get(in InterfaceTexts.Paused), answers);
        shell.Menu.InputContext = game.Tags.Get(MenuContext);
        shell.Menu.PauseReason = game.Tags.Get(PauseReason);
        AddHints(game, shell);
        return shell;
    }

    private MenuNode MakeSettingsPage()
    {
        if (_settings is null)
        {
            throw new InvalidOperationException("The settings are made before the menus.");
        }

        return _settings.MakePage();
    }

    /// <summary>SAVES: LOAD and SAVE, SAVE shut on the title, where there is no game to save.</summary>
    private MenuNode MakeSavesPage(bool inGame)
    {
        MenuNode[] sections = new MenuNode[2];
        sections[0] = new MenuNode(SaveTexts.LoadSection, _load, Array.Empty<MenuNode>());
        sections[1] = new MenuNode(SaveTexts.SaveSection, _save, Array.Empty<MenuNode>());
        sections[1].IsEnabled = inGame;
        return new MenuNode(SaveTexts.SavesPage, null, sections);
    }

    private static FlowLabels MakeFlowLabels(TextManager texts)
    {
        return new FlowLabels(texts.Get(in InterfaceTexts.Now), texts.Get(in InterfaceTexts.Time), texts.Get(in InterfaceTexts.Tracked),
            texts.Get(in InterfaceTexts.Played));
    }

    private static void AddHints(Game game, MenuShell shell)
    {
        if (game.Input is null)
        {
            return;
        }

        string back = game.Input.Hints.Get(game.Tags.Get(BackAction));
        string accept = game.Input.Hints.Get(game.Tags.Get(AcceptAction));
        string next = game.Input.Hints.Get(game.Tags.Get(NextPageAction));
        shell.AddHint(accept, game.Texts.Get(in InterfaceTexts.Choose));
        string[] sections = new string[SectionActions.Length];
        int bound = 0;
        for (int i = 0; i < SectionActions.Length; i++)
        {
            Tag section = game.Tags.Get(SectionActions[i]);
            string key = game.Input.Hints.Get(section);
            if (key.Length > 0)
            {
                sections[bound] = key;
                bound++;
            }
        }

        if (bound > 0)
        {
            Array.Resize(ref sections, bound);
            shell.AddHint(sections, game.Texts.Get(in InterfaceTexts.Section));
        }

        shell.AddHint(next, game.Texts.Get(in InterfaceTexts.Pages));
        shell.AddHint(back, game.Texts.Get(in InterfaceTexts.Back));
    }

    private void CloseHub()
    {
        if (_hub is not null)
        {
            _hub.Menu.Close();
        }
    }

    private void AskQuit()
    {
        Question question = new Question(InterfaceTexts.QuitAsk, InterfaceTexts.QuitAskLine, Quit, null, 0);
        if (_pause is not null && _pause.Menu.IsOpen)
        {
            _pause.Menu.Ask(question);
            return;
        }

        if (_hub is not null)
        {
            _hub.Menu.Ask(question);
        }
    }

    private void ClosePause()
    {
        if (_pause is not null && _game is not null && _game.UI is not null)
        {
            _game.UI.Menus.Close(_pause.Menu);
        }
    }

    private void AskMainMenu()
    {
        if (_pause is null)
        {
            return;
        }

        Question question = new Question(InterfaceTexts.MainMenuAsk, InterfaceTexts.QuitAskLine, GoToMainMenu, null, 0);
        _pause.Menu.Ask(question);
    }

    /// <summary>Leaves the game for the title, forgetting it as a new game would, in the title's scene when one is set.</summary>
    private void GoToMainMenu()
    {
        if (_game is null)
        {
            return;
        }

        ClosePause();
        _game.Saves.Reset();
        if (TitleScene.Length > 0)
        {
            _game.Scenes.Travel(TitleScene, default);
        }

        ShowTitle();
    }

    /// <summary>Loads the newest save, as Continue on the title does.</summary>
    private void Continue()
    {
        if (_game is null)
        {
            return;
        }

        int saves = _game.Saves.List(_newest);
        if (saves > 0)
        {
            LoadSave(_newest[0].Slot);
        }
    }

    private void CloseMainMenus()
    {
        if (_game is null || _game.UI is null)
        {
            return;
        }

        if (_title is not null && _title.Menu.IsOpen)
        {
            _game.UI.Menus.Close(_title.Menu);
        }

        ClosePause();
    }

    private void StartGame()
    {
        if (_title is null || _game is null || _game.UI is null)
        {
            return;
        }

        _game.UI.Menus.Close(_title.Menu);
        if (NewGameScene.Length > 0)
        {
            _game.Saves.Reset();
            _game.Scenes.Travel(NewGameScene, default);
        }
    }

    private void Quit()
    {
        if (_game is not null)
        {
            _game.RequestExit();
        }
    }
}
