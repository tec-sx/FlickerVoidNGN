namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>Hands the keyboard focus to the first control in a part of a view, as an opening menu, the page slider and focus on show do.</summary>
internal static class Focusing
{
    /// <summary>Focuses the first shown, enabled control under the element marked preferred, else the first, depth first; false when there is none.</summary>
    public static bool First(Noesis.Visual parent)
    {
        if (First(parent, true))
        {
            return true;
        }

        return First(parent, false);
    }

    private static bool First(Noesis.Visual parent, bool preferredOnly)
    {
        int count = Noesis.VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            Noesis.Visual child = (Noesis.Visual)Noesis.VisualTreeHelper.GetChild(parent, i);
            Noesis.UIElement? control = child as Noesis.UIElement;
            if (control is not null && control.Focusable && control.IsVisible && control.IsEnabled)
            {
                bool wanted = !preferredOnly || FocusPreference.GetIsPreferred(control);
                if (wanted && control.Focus())
                {
                    return true;
                }
            }

            if (First(child, preferredOnly))
            {
                return true;
            }
        }

        return false;
    }
}
