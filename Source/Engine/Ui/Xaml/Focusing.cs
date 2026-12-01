namespace FlickerVoid.Engine.Ui.Xaml;

/// <summary>Hands the keyboard focus to the first control in a part of a view, as the page slider and focus on show do.</summary>
internal static class Focusing
{
    /// <summary>Focuses the first visible, enabled control under an element, depth first; false when there is none.</summary>
    public static bool First(Noesis.Visual parent)
    {
        int count = Noesis.VisualTreeHelper.GetChildrenCount(parent);
        for (int index = 0; index < count; index++)
        {
            Noesis.Visual child = (Noesis.Visual)Noesis.VisualTreeHelper.GetChild(parent, index);
            if (child is Noesis.UIElement { Focusable: true, IsVisible: true, IsEnabled: true } control && control.Focus())
            {
                return true;
            }

            if (First(child))
            {
                return true;
            }
        }

        return false;
    }
}
