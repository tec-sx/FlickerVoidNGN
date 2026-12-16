using System;
using System.Reflection;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interface.Hub;
using Straylight.Kits.Interface.Hud;
using Straylight.Kits.Interface.Menus;
using Straylight.Kits.Interface.Title;
using Straylight.Kits.Inventory;
using Straylight.Kits.Map;

namespace Straylight.Kits.Interface;

/// <summary>
/// The interface kit, a module a game lists after the Interaction, Inventory and Map kits: the game's theme, the HUD (compass,
/// minimap, waypoint, notes, the offers of what the player points at), the hub (GAME, ITEMS and MAP pages that slide as they turn)
/// opened by <c>Input.Hub</c> or <c>Input.Back</c>, and the title's menu. A game with no interface gets none of it.
/// </summary>
public sealed class InterfaceKit : GameModule
{
    public const string HubAction = "Input.Hub";
    public const string BackAction = "Input.Back";
    public const string AcceptAction = "Input.Accept";
    public const string NavigateAction = "Input.Navigate";
    public const string NextPageAction = "Input.NextPage";
    public const string PreviousPageAction = "Input.PreviousPage";
    public const string MenuContext = "Input.Context.Menu";
    public const string PauseReason = "Pause.Menu";

    private readonly bool _showTitle;
    private readonly string _version;
    private Game? _game;
    private InterfaceSystem? _system;
    private MenuShell? _hub;
    private MenuShell? _title;
    private MenuNode? _gamePage;
    private MenuNode? _itemsPage;
    private MenuNode? _mapPage;
    private ItemsContent? _items;
    private HudModel? _hud;
    private View? _hudView;
    private Interactions? _interactions;
    private Maps? _maps;
    private Tag _hubAction;
    private Tag _backAction;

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

    /// <summary>The HUD's view model; null in a game with no interface.</summary>
    public HudModel? Hud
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

    /// <summary>The hub's menu; null in a game with no interface.</summary>
    public MenuShell? HubMenu
    {
        get
        {
            return _hub;
        }
    }

    public MenuShell? TitleMenu
    {
        get
        {
            return _title;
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

        InteractionKit? interaction;
        InventoryKit? inventory;
        MapKit? map;
        game.Modules.TryGet<InteractionKit>(out interaction);
        game.Modules.TryGet<InventoryKit>(out inventory);
        game.Modules.TryGet<MapKit>(out map);
        if (interaction is not null)
        {
            _interactions = interaction.Interactions;
        }

        if (map is not null)
        {
            _maps = map.Maps;
        }

        Assembly assembly = typeof(InterfaceKit).Assembly;
        string? folder = ViewLibrary.FindSourceFolder(assembly);
        ui.Views.AddSource(assembly, folder);
        ui.Views.SetTheme("Themes/GameTheme.xaml");
        SetActions(game, ui.Menus.Actions);
        _hud = new HudModel(game.Texts, ui.Hud.Notes);
        string hubKey = string.Empty;
        if (game.Input is not null)
        {
            hubKey = game.Input.Hints.Get(_hubAction);
        }

        _hud.Actions.HubHint.Show(hubKey, game.Texts.Get(in InterfaceTexts.Hub));
        _hudView = ui.Views.Load("Hud/HudView.xaml", _hud);
        ui.Layers.Add(_hudView, LayerStack.HudOrder);
        _hub = MakeHub(game, ui, inventory);
        _title = MakeTitle(game, ui);
        _system = new InterfaceSystem(this, game, _interactions, _maps);
        game.Frame.Add(FramePhaseType.Interface, _system);
        if (_showTitle)
        {
            ShowTitle();
        }
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }

    /// <summary>Opens the hub at its GAME page, the game held paused.</summary>
    public void OpenHub()
    {
        OpenHubAt(_gamePage);
    }

    /// <summary>Opens the hub at its ITEMS page.</summary>
    public void OpenItems()
    {
        OpenHubAt(_itemsPage);
    }

    /// <summary>Opens the hub at its MAP page.</summary>
    public void OpenMap()
    {
        OpenHubAt(_mapPage);
    }

    /// <summary>Shows the title's menu, which Back does not close.</summary>
    public void ShowTitle()
    {
        if (_title is null || _game is null || _game.UI is null)
        {
            return;
        }

        _game.UI.Menus.Open(_title.Menu);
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

    private void OpenHubAt(MenuNode? page)
    {
        if (_hub is null || _game is null || _game.UI is null || page is null)
        {
            return;
        }

        if (_items is not null && _interactions is not null)
        {
            _items.Owner = _interactions.FindPlayer();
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
    }

    private MenuShell MakeHub(Game game, UIManager ui, InventoryKit? inventory)
    {
        TextManager texts = game.Texts;
        TitleAction[] actions = new TitleAction[2];
        actions[0] = new TitleAction("01", texts.Get(in InterfaceTexts.Resume), texts.Get(in InterfaceTexts.ResumeLine), new UICommand(CloseHub));
        actions[1] = new TitleAction("02", texts.Get(in InterfaceTexts.Quit), texts.Get(in InterfaceTexts.QuitLine), new UICommand(AskQuit));
        FlowContent flow = new FlowContent(game, _maps, actions, MakeFlowLabels(texts), false, _version);
        _gamePage = new MenuNode(InterfaceTexts.GamePage, flow, Array.Empty<MenuNode>());
        int count = 1;
        if (inventory is not null)
        {
            _items = new ItemsContent(game, inventory.Inventories);
            _itemsPage = new MenuNode(InterfaceTexts.ItemsPage, _items, Array.Empty<MenuNode>());
            count++;
        }

        if (_maps is not null)
        {
            MapContent mapContent = new MapContent(game, _maps);
            _mapPage = new MenuNode(InterfaceTexts.MapPage, mapContent, Array.Empty<MenuNode>());
            count++;
        }

        MenuNode[] pages = new MenuNode[count];
        int at = 0;
        pages[at] = _gamePage;
        at++;
        if (_itemsPage is not null)
        {
            pages[at] = _itemsPage;
            at++;
        }

        if (_mapPage is not null)
        {
            pages[at] = _mapPage;
        }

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
        TitleAction[] actions = new TitleAction[2];
        actions[0] = new TitleAction("01", texts.Get(in InterfaceTexts.NewGame), texts.Get(in InterfaceTexts.NewGameLine), new UICommand(StartGame));
        actions[1] = new TitleAction("02", texts.Get(in InterfaceTexts.Quit), texts.Get(in InterfaceTexts.QuitLine), new UICommand(Quit));
        FlowContent flow = new FlowContent(game, _maps, actions, MakeFlowLabels(texts), true, _version);
        MenuNode page = new MenuNode(InterfaceTexts.GamePage, flow, Array.Empty<MenuNode>());
        MenuNode root = new MenuNode(InterfaceTexts.TitleRoot, null, new MenuNode[] { page });
        AnswerTexts answers = new AnswerTexts(texts.Get(in InterfaceTexts.Yes), texts.Get(in InterfaceTexts.No));
        MenuShell shell = MenuShell.Create(ui, root, string.Empty, answers);
        shell.Menu.InputContext = game.Tags.Get(MenuContext);
        shell.Menu.PauseReason = game.Tags.Get(PauseReason);
        shell.Menu.CanClose = false;
        AddHints(game, shell);
        return shell;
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
        if (_hub is null)
        {
            return;
        }

        Question question = new Question(InterfaceTexts.QuitAsk, InterfaceTexts.QuitAskLine, Quit, null, 0);
        _hub.Menu.Ask(question);
    }

    private void StartGame()
    {
        if (_title is not null && _game is not null && _game.UI is not null)
        {
            _game.UI.Menus.Close(_title.Menu);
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
