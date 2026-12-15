using System;
using System.Numerics;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>Three buttons 200 by 60 stacked at the top left, under a panel with pointer focus on, or off.</summary>
public sealed class PointerFocusTestsBuilder : IDisposable
{
    private readonly ControlView _view = new ControlView();
    private bool _enabled = true;
    private bool _built;

    public Noesis.Button Second
    {
        get
        {
            Build();
            return _view.Find<Noesis.Button>("Second");
        }
    }

    public PointerFocusTestsBuilder Off()
    {
        _enabled = false;
        return this;
    }

    public void MoveTo(Vector2 pixel)
    {
        Build();
        _view.MoveTo(pixel);
    }

    public void Dispose()
    {
        _view.Dispose();
    }

    private void Build()
    {
        if (_built)
        {
            return;
        }

        string enabled = "False";
        if (_enabled)
        {
            enabled = "True";
        }

        string xaml = "<StackPanel " + ControlView.Namespaces + " ui:PointerFocus.IsEnabled=\"" + enabled + "\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\">"
            + "<Button x:Name=\"First\" Width=\"200\" Height=\"60\" Content=\"First\" />"
            + "<Button x:Name=\"Second\" Width=\"200\" Height=\"60\" Content=\"Second\" />"
            + "<Button x:Name=\"Third\" Width=\"200\" Height=\"60\" Content=\"Third\" />"
            + "</StackPanel>";
        _view.Show(xaml, new EmptyModel());
        _view.Frame();
        _built = true;
    }
}
