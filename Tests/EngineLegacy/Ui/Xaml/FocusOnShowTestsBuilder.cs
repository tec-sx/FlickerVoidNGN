using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>
/// Builds a view without a GPU holding a button outside and a collapsed panel with focus on show and two buttons (First and Second),
/// or with the panel shown from the start, and can add a second panel like it or mark the second button as preferred.
/// </summary>
internal sealed class FocusOnShowTestsBuilder : IDisposable
{
    private const string Xaml = """
        <StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:ui="clr-namespace:FlickerVoid.EngineLegacy.Ui.Xaml;assembly=FlickerVoid.EngineLegacy.Ui"
                    HorizontalAlignment="Left" VerticalAlignment="Top">
          <Button x:Name="Outside" Width="200" Height="60" Content="Outside" />
          <StackPanel x:Name="Panel" ui:FocusOnShow.IsEnabled="True" Visibility="Collapsed">
            <TextBlock Text="Not a control" />
            <Button x:Name="First" Width="200" Height="60" Content="First" />
            <Button x:Name="Second" Width="200" Height="60" Content="Second" />
          </StackPanel>
        </StackPanel>
        """;

    private readonly InputState _input = new();
    private XamlView? _view;
    private Noesis.StackPanel? _added;

    public FocusOnShowTestsBuilder()
    {
        NoesisRuntime.Start(NullLogger.Instance);
    }

    public Noesis.Button Outside => Find<Noesis.Button>("Outside");

    public Noesis.StackPanel Panel => Find<Noesis.StackPanel>("Panel");

    public Noesis.Button First => Find<Noesis.Button>("First");

    public Noesis.Button Second => Find<Noesis.Button>("Second");

    private XamlView View => _view ?? Build();

    /// <summary>Makes the view with the panel showing from the start, as a game's interface starts on its title's menu.</summary>
    public void StartWithThePanelShown()
    {
        Noesis.FrameworkElement content = (Noesis.FrameworkElement)Noesis.GUI.ParseXaml(Xaml);
        Noesis.StackPanel panel = (Noesis.StackPanel)content.FindName("Panel");
        panel.Visibility = Noesis.Visibility.Visible;
        _view = new XamlView(content, 1280, 720);
        Frame();
    }

    public void FocusOutside()
    {
        Outside.Focus();
        Frame();
    }

    /// <summary>Marks the second button as the one to focus first, as a view marks the item chosen.</summary>
    public void PreferSecond() => FocusPreference.SetIsPreferred(Second, true);

    public void ShowPanel()
    {
        Panel.Visibility = Noesis.Visibility.Visible;
        Frame();
    }

    public void HidePanel()
    {
        Panel.Visibility = Noesis.Visibility.Collapsed;
        Frame();
    }

    /// <summary>Adds a panel with focus on show and a button, and returns the button.</summary>
    public Noesis.Button AddPanel()
    {
        Noesis.Button button = new() { Width = 200, Height = 60, Content = "Added" };
        _added = new Noesis.StackPanel();
        FocusOnShow.SetIsEnabled(_added, true);
        _added.Children.Add(button);
        Noesis.StackPanel root = (Noesis.StackPanel)View.Content;
        root.Children.Add(_added);
        Frame();
        return button;
    }

    public void RemoveAddedPanel()
    {
        Noesis.StackPanel root = (Noesis.StackPanel)View.Content;
        root.Children.Remove(_added);
        Frame();
    }

    public void Dispose() => _view?.Dispose();

    private T Find<T>(string name)
        where T : class => (T)View.Content.FindName(name);

    private void Frame() => View.Update(_input, 1f / 60);

    private XamlView Build()
    {
        Noesis.FrameworkElement content = (Noesis.FrameworkElement)Noesis.GUI.ParseXaml(Xaml);
        _view = new XamlView(content, 1280, 720);
        return _view;
    }
}
