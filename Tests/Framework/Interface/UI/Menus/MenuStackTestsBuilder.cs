using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Tests.Menus;

/// <summary>
/// The menus of a game's interface under test, laid out at the screen's size, with a map whose menu context reads Back (Escape),
/// Accept (Enter), Navigate (the arrows), the pages (E and Q) and the sections (1 to 3), and a hub's menu of three pages:
/// Inventory (Items, Gear), Character (Identity; Abilities with the parts Skills and Perks) and Journal (no sections, a content of
/// its own). Each node's content counts what the menu did with it.
/// </summary>
public sealed class MenuStackTestsBuilder : IDisposable
{
    public const string MenuMap = """
        {
          "actions": [
            { "id": "Input.Use", "bindings": [ { "button": "Left" } ] },
            { "id": "Input.Hub", "bindings": [ { "key": "Tab" } ] },
            { "id": "Input.Back", "bindings": [ { "key": "Escape" } ] },
            { "id": "Input.Accept", "bindings": [ { "key": "Enter" } ] },
            { "id": "Input.Navigate", "bindings": [
              { "key": "Up", "value": [0, 1] }, { "key": "Left", "value": [-1, 0] }, { "key": "Down", "value": [0, -1] }, { "key": "Right", "value": [1, 0] } ] },
            { "id": "Input.NextPage", "bindings": [ { "key": "E" } ] },
            { "id": "Input.PreviousPage", "bindings": [ { "key": "Q" } ] },
            { "id": "Input.Section.First", "bindings": [ { "key": "Number1" } ] },
            { "id": "Input.Section.Second", "bindings": [ { "key": "Number2" } ] },
            { "id": "Input.Section.Third", "bindings": [ { "key": "Number3" } ] }
          ],
          "contexts": [
            { "id": "Input.Context.World", "actions": [ "Input.Use", "Input.Hub", "Input.Back" ] },
            { "id": "Input.Context.Menu", "actions": [ "Input.Use", "Input.Back", "Input.Accept", "Input.Navigate", "Input.NextPage", "Input.PreviousPage",
              "Input.Section.First", "Input.Section.Second", "Input.Section.Third" ] }
          ],
          "world": "Input.Context.World"
        }
        """;

    // A full screen backing with three buttons one under another, each counting its presses.
    public const string Buttons = "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Background=\"#80000000\">"
        + "<StackPanel HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\">"
        + "<Button Width=\"200\" Height=\"40\" Content=\"First\" Command=\"{Binding First}\" />"
        + "<Button Width=\"200\" Height=\"40\" Content=\"Second\" Command=\"{Binding Second}\" />"
        + "<Button Width=\"200\" Height=\"40\" Content=\"Third\" Command=\"{Binding Third}\" />"
        + "</StackPanel></Grid>";

    private readonly Dictionary<string, CountingContent> _contents = new Dictionary<string, CountingContent>();
    private readonly Dictionary<string, MenuNode> _nodes = new Dictionary<string, MenuNode>();

    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public MenuStack Menus
    {
        get
        {
            return Game.UI.Menus;
        }
    }

    public Tag MenuContext { get; private set; }

    public Tag PauseReason { get; private set; }

    public MenuStack Build()
    {
        Game.WithMap(MenuMap);
        Game.Build();
        Game.UI.LayoutSize = new Vector2(1280, 720);
        MenuActions actions = Game.UI.Menus.Actions;
        actions.Back = Game.Tag("Input.Back");
        actions.Accept = Game.Tag("Input.Accept");
        actions.Navigate = Game.Tag("Input.Navigate");
        actions.NextPage = Game.Tag("Input.NextPage");
        actions.PreviousPage = Game.Tag("Input.PreviousPage");
        actions.Sections[0] = Game.Tag("Input.Section.First");
        actions.Sections[1] = Game.Tag("Input.Section.Second");
        actions.Sections[2] = Game.Tag("Input.Section.Third");
        MenuContext = Game.Tag("Input.Context.Menu");
        PauseReason = Game.Game.Tags.Declare("Pause.Menu");
        return Game.UI.Menus;
    }

    /// <summary>The hub's menu over a view of three buttons, holding the menu context.</summary>
    public Menu Hub()
    {
        MenuNode items = Node("Items");
        MenuNode gear = Node("Gear");
        MenuNode inventory = Node("Inventory", items, gear);
        MenuNode identity = Node("Identity");
        MenuNode abilities = Node("Abilities", Node("Skills"), Node("Perks"));
        MenuNode character = Node("Character", identity, abilities);
        MenuNode journal = Node("Journal");
        MenuNode root = new MenuNode(Text("Hub"), null, new MenuNode[] { inventory, character, journal });
        _nodes["Hub"] = root;
        View view = Game.UI.Views.Parse(Buttons, new ButtonsModel());
        Menu menu = new Menu(view, root);
        menu.InputContext = MenuContext;
        return menu;
    }

    /// <summary>A menu of one page with a content of its own, over a view of three buttons.</summary>
    public Menu Single(string name, ButtonsModel model)
    {
        MenuNode page = Node(name + ".Page");
        MenuNode root = new MenuNode(Text(name), null, new MenuNode[] { page });
        View view = Game.UI.Views.Parse(Buttons, model);
        Menu menu = new Menu(view, root);
        menu.InputContext = MenuContext;
        return menu;
    }

    public MenuNode Node(string name)
    {
        CountingContent content = new CountingContent();
        _contents[name] = content;
        MenuNode node = new MenuNode(Text(name), content, Array.Empty<MenuNode>());
        _nodes[name] = node;
        return node;
    }

    public MenuNode Node(string name, params MenuNode[] children)
    {
        MenuNode node = new MenuNode(Text(name), null, children);
        _nodes[name] = node;
        return node;
    }

    public CountingContent Content(string name)
    {
        return _contents[name];
    }

    public MenuNode Find(string name)
    {
        return _nodes[name];
    }

    public static LocalizedText Text(string name)
    {
        return new LocalizedText("Menu." + name, name, null);
    }

    /// <summary>Presses the key for a frame and lets it go the next.</summary>
    public void Tap(Key key)
    {
        Game.Press(key);
        Game.Frame();
        Game.Release(key);
        Game.Frame();
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}

/// <summary>A menu's content that counts how often it was shown, hidden and kept up, and takes Back while it is told to.</summary>
public sealed class CountingContent : MenuContent
{
    public int Shows;
    public int Hides;
    public int Refreshes;
    public int Backs;
    public int TakesBack;

    /// <summary>The call that throws: Show, Hide, Refresh or HandleBack.</summary>
    public string? Throws;

    /// <summary>Closed as this hides.</summary>
    public Menu? ClosesAsItHides;

    private void Do(string call)
    {
        if (call == Throws)
        {
            throw new InvalidOperationException("The page's " + call + " went wrong.");
        }
    }

    public override void Show()
    {
        Shows++;
        Do(nameof(Show));
    }

    public override void Hide()
    {
        Hides++;
        if (ClosesAsItHides is not null)
        {
            ClosesAsItHides.Close();
        }

        Do(nameof(Hide));
    }

    public override void Refresh()
    {
        Refreshes++;
        Do(nameof(Refresh));
    }

    public override bool HandleBack()
    {
        Backs++;
        Do(nameof(HandleBack));
        if (TakesBack > 0)
        {
            TakesBack--;
            return true;
        }

        return false;
    }
}

/// <summary>Three commands, counting their runs.</summary>
public sealed class ButtonsModel
{
    public CountingCommand First { get; } = new CountingCommand();

    public CountingCommand Second { get; } = new CountingCommand();

    public CountingCommand Third { get; } = new CountingCommand();
}
