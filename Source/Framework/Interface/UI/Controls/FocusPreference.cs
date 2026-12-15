namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Marks a control as the one to take the focus when its part of a view arrives, such as the item chosen before
/// (<c>ui:FocusPreference.IsPreferred="{Binding IsChosen}"</c>): a menu that opens hands the focus to its first preferred control,
/// else to its first.
/// </summary>
public sealed class FocusPreference : Noesis.DependencyObject
{
    public static readonly Noesis.DependencyProperty IsPreferredProperty = Noesis.DependencyProperty.RegisterAttached(
        "IsPreferred",
        typeof(bool),
        typeof(FocusPreference),
        new Noesis.PropertyMetadata(false));

    public static bool GetIsPreferred(Noesis.DependencyObject element)
    {
        return (bool)element.GetValue(IsPreferredProperty);
    }

    public static void SetIsPreferred(Noesis.DependencyObject element, bool value)
    {
        element.SetValue(IsPreferredProperty, value);
    }
}
