using System;
using System.Globalization;
using System.Numerics;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Interface.UI.Controls;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>A pan and zoom 400 by 300 at the top left holding a plan 1000 by 800, its pointer driven by the game's mouse.</summary>
public sealed class PanZoomTestsBuilder : IDisposable
{
    private readonly ControlView _view = new ControlView();
    private string _centre = "0,0";
    private bool _built;

    public PanZoom Map
    {
        get
        {
            Build();
            return _view.Find<PanZoom>("Map");
        }
    }

    public Noesis.Border Plan
    {
        get
        {
            Build();
            return _view.Find<Noesis.Border>("Plan");
        }
    }

    /// <summary>Gives the pan and zoom its centre in the XAML, before it or its plan is laid out.</summary>
    public PanZoomTestsBuilder WithCentre(float x, float y)
    {
        _centre = x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture);
        return this;
    }

    public void Drag(Vector2 from, Vector2 to)
    {
        Build();
        _view.MoveTo(from);
        _view.Press(MouseButton.Left);
        _view.MoveTo(to);
        _view.Release(MouseButton.Left);
    }

    public void Wheel(Vector2 at, float notches)
    {
        Build();
        _view.MoveTo(at);
        _view.Game.Scroll(notches);
        _view.Frame();
    }

    /// <summary>Whether a press at the place is the interface's.</summary>
    public bool IsOver(Vector2 at)
    {
        Build();
        return _view.Game.UI.IsOverView(at);
    }

    public void Frame()
    {
        Build();
        _view.Frame();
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

        _built = true;
        string xaml = "<Grid " + ControlView.Namespaces + ">"
            + "<ui:PanZoom x:Name=\"Map\" Width=\"400\" Height=\"300\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" Center=\"" + _centre + "\">"
            + "<Border x:Name=\"Plan\" Width=\"1000\" Height=\"800\" Background=\"Gray\" /></ui:PanZoom></Grid>";
        _view.Show(xaml, new EmptyModel());
    }
}
