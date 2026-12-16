using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The controls drawn over the viewport: Unreal-style tool and view icons in the top left, the tool rail down the left edge, and
/// Blender's navigation gizmo with its pan and zoom handles in the top right.
/// </summary>
public sealed partial class ViewportOverlay : UserControl
{
    public ViewportOverlay()
    {
        AvaloniaXamlLoader.Load(this);
        Control bars = this.GetControl<Control>("TopBars");
        bars.SizeChanged += HandleTopBarsSized;
    }

    /// <summary>Keeps the gizmo, the tool rail and the warnings under the top bars, however many rows they wrap onto.</summary>
    private void HandleTopBarsSized(object? sender, SizeChangedEventArgs e)
    {
        Control bars = (Control)sender!;
        double below = bars.Margin.Top + e.NewSize.Height + 8;
        Control gizmo = this.GetControl<Control>("Gizmo");
        Control rail = this.GetControl<Control>("Rail");
        Control toasts = this.GetControl<Control>("Toasts");
        gizmo.Margin = new Avalonia.Thickness(12, below, 12, 0);
        rail.Margin = new Avalonia.Thickness(12, below + 2, 0, 0);
        toasts.Margin = new Avalonia.Thickness(60, below + 4, 60, 0);
    }
}
