namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>
/// Marks a control as the one to take the focus when its part of a view arrives, such as the item chosen before
/// (<c>ui:FocusPreference.IsPreferred="{Binding IsChosen}"</c>); the page slider and focus on show hand the focus to the first
/// preferred control, else to the first.
/// </summary>
public sealed class FocusPreference : Noesis.DependencyObject
{
    public static readonly Noesis.DependencyProperty IsPreferredProperty = Noesis.DependencyProperty.RegisterAttached(
        "IsPreferred",
        typeof(bool),
        typeof(FocusPreference),
        new Noesis.PropertyMetadata(false));

    public static bool GetIsPreferred(Noesis.DependencyObject element) => (bool)element.GetValue(IsPreferredProperty);

    public static void SetIsPreferred(Noesis.DependencyObject element, bool value) => element.SetValue(IsPreferredProperty, value);
}
