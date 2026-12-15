using System;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Layers;

/// <summary>The layers under test in a game's interface, with views that fill the screen and take hits, or a block at the top left.</summary>
public sealed class LayerStackTestsBuilder : IDisposable
{
    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public LayerStack Build()
    {
        Game.Build();
        return Game.UI.Layers;
    }

    /// <summary>A view filling the screen with a background, so it takes hits everywhere.</summary>
    public View Filled(string name)
    {
        string xaml = "<Border xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Background=\"#80000000\" />";
        View view = Game.UI.Views.Parse(xaml, new EmptyModel());
        view.Root.Name = name;
        return view;
    }

    /// <summary>A view of a 300 by 300 block at the top left of the layout, the rest of it hit by nothing.</summary>
    public View Block()
    {
        string xaml = "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">"
            + "<Border Width=\"300\" Height=\"300\" Background=\"White\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" /></Grid>";
        return Game.UI.Views.Parse(xaml, new EmptyModel());
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}
