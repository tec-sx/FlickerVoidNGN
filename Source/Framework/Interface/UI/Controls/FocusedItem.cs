namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Set on a part of a view whose controls stand for items, such as a page of settings rows: the data context of whichever control
/// in it takes the keyboard focus becomes the part's <c>Item</c>, which a view model reads through a binding
/// (<c>ui:FocusedItem.Item="{Binding Focused, Mode=OneWayToSource}"</c>) to show what is in focus. The last item stays while the
/// focus is away.
/// </summary>
public sealed class FocusedItem : Noesis.DependencyObject
{
    public static readonly Noesis.DependencyProperty IsEnabledProperty = Noesis.DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(FocusedItem),
        new Noesis.PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly Noesis.DependencyProperty ItemProperty = Noesis.DependencyProperty.RegisterAttached(
        "Item",
        typeof(object),
        typeof(FocusedItem),
        new Noesis.PropertyMetadata(null));

    public static bool GetIsEnabled(Noesis.DependencyObject element)
    {
        return (bool)element.GetValue(IsEnabledProperty);
    }

    public static void SetIsEnabled(Noesis.DependencyObject element, bool value)
    {
        element.SetValue(IsEnabledProperty, value);
    }

    public static object? GetItem(Noesis.DependencyObject element)
    {
        return element.GetValue(ItemProperty);
    }

    public static void SetItem(Noesis.DependencyObject element, object? value)
    {
        element.SetValue(ItemProperty, value);
    }

    private static void OnIsEnabledChanged(Noesis.DependencyObject element, Noesis.DependencyPropertyChangedEventArgs change)
    {
        Noesis.UIElement? part = element as Noesis.UIElement;
        if (part is null)
        {
            return;
        }

        part.GotKeyboardFocus -= HandleGotKeyboardFocus;
        if ((bool)change.NewValue)
        {
            part.GotKeyboardFocus += HandleGotKeyboardFocus;
        }
    }

    private static void HandleGotKeyboardFocus(object sender, Noesis.KeyboardFocusChangedEventArgs e)
    {
        Noesis.UIElement part = (Noesis.UIElement)sender;
        Noesis.FrameworkElement? focused = e.NewFocus as Noesis.FrameworkElement;
        object? item = null;
        if (focused is not null)
        {
            item = focused.DataContext;
        }

        // The current value keeps the binding that hands the item to the view model.
        part.SetCurrentValue(ItemProperty, item);
    }
}
