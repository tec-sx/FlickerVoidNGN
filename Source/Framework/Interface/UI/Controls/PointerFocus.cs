namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Hands the keyboard focus to the control the pointer moves over, below an element that turns it on
/// (<c>ui:PointerFocus.IsEnabled="True"</c>), so the pointer and the keys light the same one control: controls need one lit look
/// only, the focused one.
/// </summary>
public sealed class PointerFocus : Noesis.DependencyObject
{
    public static readonly Noesis.DependencyProperty IsEnabledProperty = Noesis.DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(PointerFocus),
        new Noesis.PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(Noesis.DependencyObject element)
    {
        return (bool)element.GetValue(IsEnabledProperty);
    }

    public static void SetIsEnabled(Noesis.DependencyObject element, bool value)
    {
        element.SetValue(IsEnabledProperty, value);
    }

    private static void OnIsEnabledChanged(Noesis.DependencyObject element, Noesis.DependencyPropertyChangedEventArgs change)
    {
        Noesis.UIElement? container = element as Noesis.UIElement;
        if (container is null)
        {
            return;
        }

        container.PreviewMouseMove -= HandleMoved;
        if ((bool)change.NewValue)
        {
            container.PreviewMouseMove += HandleMoved;
        }
    }

    private static void HandleMoved(object sender, Noesis.MouseEventArgs e)
    {
        Noesis.DependencyObject? over = e.Source as Noesis.DependencyObject;
        while (over is not null && !ReferenceEquals(over, sender))
        {
            Noesis.UIElement? control = over as Noesis.UIElement;
            if (control is not null && control.Focusable && control.IsEnabled && control.IsVisible)
            {
                if (!control.IsKeyboardFocused)
                {
                    control.Focus();
                }

                return;
            }

            over = Noesis.VisualTreeHelper.GetParent(over);
        }
    }
}
