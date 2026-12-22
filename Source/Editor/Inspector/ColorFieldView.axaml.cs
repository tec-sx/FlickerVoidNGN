using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace Straylight.Editor.Inspector;

/// <summary>Expands a display swatch to edit linear channels without going through the byte picker.</summary>
public sealed partial class ColorFieldView : UserControl
{
    public static readonly StyledProperty<bool> IsExpandedProperty = AvaloniaProperty.Register<ColorFieldView, bool>(
        nameof(IsExpanded), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<bool> ShowHexProperty = AvaloniaProperty.Register<ColorFieldView, bool>(nameof(ShowHex));

    public ColorFieldView()
    {
        InitializeComponent();
    }

    public bool IsExpanded
    {
        get { return GetValue(IsExpandedProperty); }
        set { SetValue(IsExpandedProperty, value); }
    }

    public bool ShowHex
    {
        get { return GetValue(ShowHexProperty); }
        set { SetValue(ShowHexProperty, value); }
    }
}
