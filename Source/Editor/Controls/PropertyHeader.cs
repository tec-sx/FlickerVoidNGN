using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Straylight.Editor.Controls;

/// <summary>The active property panel's icon, editable subject and context.</summary>
public sealed class PropertyHeader : TemplatedControl
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<PropertyHeader, string?>(nameof(Title));
    public static readonly StyledProperty<string?> KindProperty = AvaloniaProperty.Register<PropertyHeader, string?>(nameof(Kind));
    public static readonly StyledProperty<Geometry?> IconProperty = AvaloniaProperty.Register<PropertyHeader, Geometry?>(nameof(Icon));

    public string? Title
    {
        get { return GetValue(TitleProperty); }
        set { SetValue(TitleProperty, value); }
    }

    public string? Kind
    {
        get { return GetValue(KindProperty); }
        set { SetValue(KindProperty, value); }
    }

    public Geometry? Icon
    {
        get { return GetValue(IconProperty); }
        set { SetValue(IconProperty, value); }
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Classes.Set("compact", e.NewSize.Width < 270);
    }
}
