using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

using Straylight.Editor.Viewports;

namespace Straylight.Editor.Props;

/// <summary>The trial's bar over the view.</summary>
public sealed partial class PropTrialView : UserControl
{
    public PropTrialView()
    {
        InitializeComponent();
    }

    // The keys of the trial are the view's, not the button's.
    private void HandleClick(object? sender, RoutedEventArgs e)
    {
        MainWindow? window = this.FindAncestorOfType<MainWindow>();
        ViewportControl? view = window?.FindControl<ViewportControl>("Viewport");
        view?.Focus();
    }
}
