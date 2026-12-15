using System;
using System.Numerics;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>
/// A view of the controls under test shown over a game's screen, laid out at the screen's size so a unit is a pixel; the controls
/// are named in the <c>ui</c> namespace of the XAML.
/// </summary>
public sealed class ControlView : IDisposable
{
    public const string Namespaces = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" "
        + "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" "
        + "xmlns:ui=\"clr-namespace:Straylight.Framework.Interface.UI.Controls;assembly=Straylight.Framework.Interface.UI\"";

    private View? _view;

    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public View View
    {
        get
        {
            return _view!;
        }
    }

    /// <summary>Starts the game and shows the XAML, whose root names <see cref="Namespaces"/>, over its screen.</summary>
    public View Show(string xaml, object viewModel)
    {
        Game.Build();
        Game.UI.LayoutSize = new Vector2(1280, 720);
        _view = Game.UI.Views.Parse(xaml, viewModel);
        Game.UI.Layers.Add(_view, 0);
        return _view;
    }

    public T Find<T>(string name)
        where T : class
    {
        return UIManagerTestsBuilder.Find<T>(View, name);
    }

    public void Frame()
    {
        Game.Frame();
    }

    public void Frame(float seconds)
    {
        Game.Frame(seconds);
    }

    public void MoveTo(Vector2 pixel)
    {
        Game.Point(pixel.X, pixel.Y);
        Game.Frame();
    }

    public void Press(MouseButton button)
    {
        Game.Press(button);
        Game.Frame();
    }

    public void Release(MouseButton button)
    {
        Game.Release(button);
        Game.Frame();
    }

    /// <summary>Clicks the middle of the element.</summary>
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
