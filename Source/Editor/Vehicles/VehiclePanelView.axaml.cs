using System.Numerics;

using Avalonia.Controls;

namespace Straylight.Editor.Vehicles;

/// <summary>The vehicle creator's cards.</summary>
public sealed partial class VehiclePanelView : UserControl
{
    public VehiclePanelView()
    {
        InitializeComponent();
        Curve.CurveChanged += HandleCurveChanged;
    }

    private void HandleCurveChanged(Vector2[] points)
    {
        VehicleEditorViewModel? editor = DataContext as VehicleEditorViewModel;
        editor?.SetCurve(points);
    }
}
