using System;
using Straylight.Framework.Interface.UI.Controls;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>
/// A view holding a button outside and a collapsed panel with focus on show and two buttons (First and Second), or with the panel
/// shown from the start; it can add a second panel like it, or mark the second button preferred.
/// </summary>
public sealed class FocusOnShowTestsBuilder : IDisposable
{
    private const string Xaml = "<StackPanel " + ControlView.Namespaces + " HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\">"
        + "<Button x:Name=\"Outside\" Width=\"200\" Height=\"60\" Content=\"Outside\" />"
        + "<StackPanel x:Name=\"Panel\" ui:FocusOnShow.IsEnabled=\"True\" Visibility=\"{Visibility}\">"
        + "<TextBlock Text=\"Not a control\" />"
        + "<Button x:Name=\"First\" Width=\"200\" Height=\"60\" Content=\"First\" />"
        + "<Button x:Name=\"Second\" Width=\"200\" Height=\"60\" Content=\"Second\" />"
        + "</StackPanel></StackPanel>";

    private readonly ControlView _view = new ControlView();
    private Noesis.StackPanel? _added;
    private bool _built;

    public Noesis.Button Outside
    {
        get
        {
            return Find<Noesis.Button>("Outside");
        }
    }

    public Noesis.StackPanel Panel
    {
        get
        {
            return Find<Noesis.StackPanel>("Panel");
        }
    }

    public Noesis.Button First
    {
        get
        {
            return Find<Noesis.Button>("First");
        }
    }

    public Noesis.Button Second
    {
        get
        {
            return Find<Noesis.Button>("Second");
        }
    }

    /// <summary>Makes the view with the panel showing from the start, as a game's interface starts on its title's menu.</summary>
    public void StartWithThePanelShown()
    {
        Build("Visible");
        _view.Frame();
    }

    public void FocusOutside()
    {
        Outside.Focus();
        _view.Frame();
    }

    /// <summary>Marks the second button as the one to focus first, as a view marks the item chosen.</summary>
    public void PreferSecond()
    {
        FocusPreference.SetIsPreferred(Second, true);
    }

    public void ShowPanel()
    {
        Panel.Visibility = Noesis.Visibility.Visible;
        _view.Frame();
    }

    public void HidePanel()
    {
        Panel.Visibility = Noesis.Visibility.Collapsed;
        _view.Frame();
    }

    /// <summary>Adds a panel with focus on show and a button, and returns the button.</summary>
    public Noesis.Button AddPanel()
    {
        Noesis.Button button = new Noesis.Button();
        button.Width = 200;
        button.Height = 60;
        button.Content = "Added";
        _added = new Noesis.StackPanel();
        FocusOnShow.SetIsEnabled(_added, true);
        _added.Children.Add(button);
        Root().Children.Add(_added);
        _view.Frame();
        return button;
    }

    public void RemoveAddedPanel()
    {
        Root().Children.Remove(_added);
        _view.Frame();
    }

    public void Dispose()
    {
        _view.Dispose();
    }

    private Noesis.StackPanel Root()
    {
        if (!_built)
        {
            Build("Collapsed");
        }

        return (Noesis.StackPanel)_view.View.Root;
    }

    private T Find<T>(string name)
        where T : class
    {
        if (!_built)
        {
            Build("Collapsed");
        }

        return _view.Find<T>(name);
    }

    private void Build(string visibility)
    {
        string xaml = Xaml.Replace("{Visibility}", visibility, StringComparison.Ordinal);
        _view.Show(xaml, new EmptyModel());
        _built = true;
    }
}
