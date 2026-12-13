using System.Numerics;

using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>Builds a pan and zoom 400 by 300 at the top left of a view without a GPU, holding a plan 1000 by 800, and drives its pointer.</summary>
internal sealed class PanZoomTestsBuilder : IDisposable
{
    private readonly InputState _input = new();
    private XamlView? _view;
    private string _centre = "0,0";

    public PanZoomTestsBuilder()
    {
        NoesisRuntime.Start(NullLogger.Instance);
    }

    public PanZoom Map => (PanZoom)View.Content.FindName("Map");

    public Noesis.Border Plan => (Noesis.Border)View.Content.FindName("Plan");

    private XamlView View => _view ?? Build();

    /// <summary>Gives the pan and zoom its centre in the XAML, before it or its plan is laid out.</summary>
    public PanZoomTestsBuilder WithCentre(float x, float y)
    {
        _centre = FormattableString.Invariant($"{x},{y}");
        return this;
    }

    public void Drag(Vector2 from, Vector2 to)
    {
        MoveTo(from);
        _input.PressButton(Silk.NET.Input.MouseButton.Left);
        Frame();
        MoveTo(to);
        _input.ReleaseButton(Silk.NET.Input.MouseButton.Left);
        Frame();
    }

    public void Wheel(Vector2 at, float notches)
    {
        MoveTo(at);
        _input.Scroll(notches);
        Frame();
    }

    public void Frame()
    {
        View.Update(_input, 1f / 60);
        _input.EndFrame();
    }

    public void Dispose() => _view?.Dispose();

    private void MoveTo(Vector2 position)
    {
        _input.MoveMouse(position);
        Frame();
    }

    private XamlView Build()
    {
        string xaml = $$"""
            <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                  xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                  xmlns:ui="clr-namespace:FlickerVoid.EngineLegacy.Ui.Xaml;assembly=FlickerVoid.EngineLegacy.Ui">
              <ui:PanZoom x:Name="Map" Width="400" Height="300" HorizontalAlignment="Left" VerticalAlignment="Top" Center="{{_centre}}">
                <Border x:Name="Plan" Width="1000" Height="800" Background="Gray" />
              </ui:PanZoom>
            </Grid>
            """;
        Noesis.FrameworkElement content = (Noesis.FrameworkElement)Noesis.GUI.ParseXaml(xaml);
        _view = new XamlView(content, 1280, 720);
        return _view;
    }
}
