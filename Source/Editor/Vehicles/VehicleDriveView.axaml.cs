using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

using Straylight.Editor.Viewports;

namespace Straylight.Editor.Vehicles;

/// <summary>The test drive's bar over the view.</summary>
public sealed partial class VehicleDriveView : UserControl
{
    public VehicleDriveView()
    {
        InitializeComponent();
    }

    // The keys that drive are the view's, not the button's.
    private void HandleClick(object? sender, RoutedEventArgs e)
    {
        MainWindow? window = this.FindAncestorOfType<MainWindow>();
        ViewportControl? view = window?.FindControl<ViewportControl>("Viewport");
        view?.Focus();
    }
}
