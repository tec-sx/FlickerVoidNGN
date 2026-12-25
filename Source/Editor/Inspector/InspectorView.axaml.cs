using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Avalonia.Interactivity;
using Avalonia.Threading;

using Straylight.Editor.Controls;
using Straylight.Editor.Core.Menus;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Inspector;

/// <summary>Shows the inspector and refreshes it ten times a second, so gizmo drags and other changes appear in its fields.</summary>
public sealed partial class InspectorView : UserControl
{
    public static FuncValueConverter<string, string> ChoiceName { get; } = new FuncValueConverter<string, string>(FormatChoice);

    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(100) };

    public InspectorView()
    {
        AvaloniaXamlLoader.Load(this);
        _refresh.Tick += HandleRefreshTick;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _refresh.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _refresh.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Opens the searchable Add Component menu, the components grouped by module.</summary>
    private void OnAddComponentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control button && DataContext is InspectorViewModel inspector)
        {
            SearchMenu.Show(button, inspector.AddChoices, MenuGrouping.Separators);
        }
    }

    private void HandleRefreshTick(object? sender, EventArgs e)
    {
        if (DataContext is InspectorViewModel inspector)
        {
            inspector.Refresh();
        }
    }

    private static string FormatChoice(string? word)
    {
        return DisplayNames.FromIdentifier(word ?? "");
    }

    private void OnEditInLandscape(object? sender, RoutedEventArgs e)
    {
        Window? window = TopLevel.GetTopLevel(this) as Window;
        MainWindowViewModel? main = window?.DataContext as MainWindowViewModel;
        if (main is null || main.Viewport.Selection.Selected is null)
        {
            return;
        }

        main.Viewport.ChooseLandscape();
        main.Viewport.TakeToolOf(main.Viewport.Selection.Selected);
    }

    private void OnAskNotice(object? sender, RoutedEventArgs e)
    {
        Window? window = TopLevel.GetTopLevel(this) as Window;
        MainWindowViewModel? main = window?.DataContext as MainWindowViewModel;
        if (main is not null)
        {
            main.Viewport.ToggleNotice();
        }
    }

    private void OnEditBuilding(object? sender, RoutedEventArgs e)
    {
        Window? window = TopLevel.GetTopLevel(this) as Window;
        MainWindowViewModel? main = window?.DataContext as MainWindowViewModel;
        if (main is not null && !main.Viewport.IsArchitect && !main.Viewport.IsDrawingBuilding)
        {
            main.Viewport.EditSelected();
        }
    }
}
