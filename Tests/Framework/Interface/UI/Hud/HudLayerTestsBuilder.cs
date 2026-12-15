using System;
using System.Numerics;
using Straylight.Framework.Interface.UI.Hud;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Hud;

/// <summary>The HUD under test in a game's interface laid out at the screen's own size, 1280 by 720, so a unit of the layout is a pixel.</summary>
public sealed class HudLayerTestsBuilder : IDisposable
{
    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public HudLayer Build()
    {
        Game.Build();
        Game.UI.LayoutSize = new Vector2(1280, 720);
        return Game.UI.Hud;
    }

    /// <summary>A named block that takes hits.</summary>
    public View Panel(string name, int width, int height)
    {
        string xaml = "<Border xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Width=\"" + width + "\" Height=\"" + height
            + "\" Background=\"White\" />";
        View view = Game.UI.Views.Parse(xaml, new EmptyModel());
        view.Root.Name = name;
        return view;
    }

    /// <summary>The name of the innermost element hit at the pixel, or null.</summary>
    public string? HitAt(float x, float y)
    {
        object? hit = Game.UI.FindTopElement(new Vector2(x, y));
        Noesis.FrameworkElement? element = hit as Noesis.FrameworkElement;
        if (element is null)
        {
            return null;
        }

        return element.Name;
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}
