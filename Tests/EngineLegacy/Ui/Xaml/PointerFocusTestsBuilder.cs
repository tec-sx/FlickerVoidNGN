using System.Numerics;

using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>Builds a view without a GPU holding three buttons 200 by 60 stacked at the top left, under a panel with pointer focus on, or off.</summary>
internal sealed class PointerFocusTestsBuilder : IDisposable
{
    private readonly InputState _input = new();
    private XamlView? _view;
    private bool _enabled = true;

    public PointerFocusTestsBuilder()
    {
        NoesisRuntime.Start(NullLogger.Instance);
    }

    public Noesis.Button Second => (Noesis.Button)View.Content.FindName("Second");

    private XamlView View => _view ?? Build();

    public PointerFocusTestsBuilder Off()
    {
        _enabled = false;
        return this;
    }

    public void MoveTo(Vector2 position)
    {
        _input.MoveMouse(position);
        View.Update(_input, 1f / 60);
        _input.EndFrame();
    }

    public void Dispose() => _view?.Dispose();

    private XamlView Build()
    {
        string enabled = _enabled ? "True" : "False";
        string xaml = $"""
            <StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                        xmlns:ui="clr-namespace:FlickerVoid.EngineLegacy.Ui.Xaml;assembly=FlickerVoid.EngineLegacy.Ui"
                        ui:PointerFocus.IsEnabled="{enabled}" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Button x:Name="First" Width="200" Height="60" Content="First" />
              <Button x:Name="Second" Width="200" Height="60" Content="Second" />
              <Button x:Name="Third" Width="200" Height="60" Content="Third" />
            </StackPanel>
            """;
        Noesis.FrameworkElement content = (Noesis.FrameworkElement)Noesis.GUI.ParseXaml(xaml);
        _view = new XamlView(content, 1280, 720);
        return _view;
    }
}
