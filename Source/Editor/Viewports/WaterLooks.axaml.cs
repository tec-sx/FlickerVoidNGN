using System.Collections.Generic;

using Avalonia;
using Avalonia.Controls;

using Straylight.Editor.Core.Water;

namespace Straylight.Editor.Viewports;

/// <summary>The looks of water to choose from, by their pictures.</summary>
public sealed partial class WaterLooks : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<WaterLookSwatch>?> LooksProperty =
        AvaloniaProperty.Register<WaterLooks, IReadOnlyList<WaterLookSwatch>?>(nameof(Looks));

    public WaterLooks()
    {
        InitializeComponent();
    }

    public IReadOnlyList<WaterLookSwatch>? Looks
    {
        get { return GetValue(LooksProperty); }
        set { SetValue(LooksProperty, value); }
    }
}
