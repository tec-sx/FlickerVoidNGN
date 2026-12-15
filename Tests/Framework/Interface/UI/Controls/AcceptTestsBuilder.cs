using System;
using System.Numerics;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Interface.UI.Tests.Menus;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>A menu over two radio buttons (First and Second) whose accept runs a command that counts its runs; Enter is the menus' Accept.</summary>
public sealed class AcceptTestsBuilder : IDisposable
{
    private const string Xaml = "<StackPanel " + ControlView.Namespaces + " HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\">"
        + "<RadioButton x:Name=\"First\" Width=\"200\" Height=\"60\" Content=\"First\" ui:Accept.Command=\"{Binding Press}\" />"
        + "<RadioButton x:Name=\"Second\" Width=\"200\" Height=\"60\" Content=\"Second\" ui:Accept.Command=\"{Binding Press}\" />"
        + "</StackPanel>";

    private readonly CommandModel _model = new CommandModel();
    private View? _view;

    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public int Runs
    {
        get
        {
            return _model.Press.Runs;
        }
    }

    public Noesis.RadioButton First
    {
        get
        {
            return UIManagerTestsBuilder.Find<Noesis.RadioButton>(_view!, "First");
        }
    }

    public Noesis.RadioButton Second
    {
        get
        {
            return UIManagerTestsBuilder.Find<Noesis.RadioButton>(_view!, "Second");
        }
    }

    public void Build()
    {
        Game.WithMap(MenuStackTestsBuilder.MenuMap);
        Game.Build();
        Game.UI.LayoutSize = new Vector2(1280, 720);
        Game.UI.Menus.Actions.Accept = Game.Tag("Input.Accept");
        _view = Game.UI.Views.Parse(Xaml, _model);
        MenuNode page = new MenuNode(new LocalizedText("Menu.Page", "Page", null), null, Array.Empty<MenuNode>());
        MenuNode root = new MenuNode(new LocalizedText("Menu.Root", "Root", null), null, new MenuNode[] { page });
        Menu menu = new Menu(_view, root);
        menu.InputContext = Game.Tag("Input.Context.Menu");
        Game.UI.Menus.Open(menu);
        Game.Frame();
    }

    public void PressEnter()
    {
        Game.Press(Key.Enter);
        Game.Frame();
        Game.Release(Key.Enter);
        Game.Frame();
    }

    public void Click(Noesis.FrameworkElement element)
    {
        Noesis.Point centre = element.PointToScreen(new Noesis.Point(element.ActualWidth / 2, element.ActualHeight / 2));
        Game.Click(centre.X, centre.Y);
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}
