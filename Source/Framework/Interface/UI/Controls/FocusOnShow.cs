namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Set on a part of a view that comes and goes over the rest, such as a question (<c>ui:FocusOnShow.IsEnabled="True"</c>): when it
/// shows, or is added showing, its first control takes the keyboard focus, a preferred one first, and when it hides or is removed
/// the focus goes back to where it was.
/// </summary>
public sealed class FocusOnShow : Noesis.DependencyObject
{
    public static readonly Noesis.DependencyProperty IsEnabledProperty = Noesis.DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(FocusOnShow),
        new Noesis.PropertyMetadata(false, OnIsEnabledChanged));

    private static readonly Noesis.DependencyProperty ReturnToProperty = Noesis.DependencyProperty.RegisterAttached(
        "ReturnTo",
        typeof(Noesis.UIElement),
        typeof(FocusOnShow),
        new Noesis.PropertyMetadata(null));

    private static readonly Noesis.DependencyProperty RetryProperty = Noesis.DependencyProperty.RegisterAttached(
        "Retry",
        typeof(FocusRetry),
        typeof(FocusOnShow),
        new Noesis.PropertyMetadata(null));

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
        Noesis.FrameworkElement? part = element as Noesis.FrameworkElement;
        if (part is null)
        {
            return;
        }

        part.Loaded -= HandleLoaded;
        part.Unloaded -= HandleUnloaded;
        part.IsVisibleChanged -= HandleIsVisibleChanged;
        if ((bool)change.NewValue)
        {
            part.Loaded += HandleLoaded;
            part.Unloaded += HandleUnloaded;
            part.IsVisibleChanged += HandleIsVisibleChanged;
        }
    }

    private static void HandleLoaded(object sender, Noesis.RoutedEventArgs e)
    {
        Noesis.FrameworkElement part = (Noesis.FrameworkElement)sender;
        if (part.IsVisible)
        {
            Take(part);
        }
    }

    private static void HandleUnloaded(object sender, Noesis.RoutedEventArgs e)
    {
        GiveBack((Noesis.FrameworkElement)sender);
    }

    private static void HandleIsVisibleChanged(object sender, Noesis.DependencyPropertyChangedEventArgs e)
    {
        Noesis.FrameworkElement part = (Noesis.FrameworkElement)sender;
        if ((bool)e.NewValue)
        {
            Take(part);
        }
        else
        {
            GiveBack(part);
        }
    }

    private static void Take(Noesis.FrameworkElement part)
    {
        Noesis.Keyboard? keyboard = part.Keyboard;
        Noesis.UIElement? focused = null;
        if (keyboard is not null)
        {
            focused = keyboard.FocusedElement;
        }

        if (focused is not null && !IsInside(focused, part))
        {
            part.SetValue(ReturnToProperty, focused);
        }

        if (Focusing.First(part))
        {
            return;
        }

        // Its controls count as shown only after the layout that follows, so they are tried once more then.
        FocusRetry? retry = (FocusRetry?)part.GetValue(RetryProperty);
        if (retry is null)
        {
            retry = new FocusRetry(part);
            part.SetValue(RetryProperty, retry);
        }

        retry.Arm();
    }

    private static void GiveBack(Noesis.FrameworkElement part)
    {
        Noesis.UIElement? returnTo = (Noesis.UIElement?)part.GetValue(ReturnToProperty);
        part.ClearValue(ReturnToProperty);
        if (returnTo is not null && returnTo.IsVisible)
        {
            returnTo.Focus();
        }
    }

    private static bool IsInside(Noesis.UIElement element, Noesis.FrameworkElement part)
    {
        Noesis.DependencyObject? at = element;
        while (at is not null)
        {
            if (ReferenceEquals(at, part))
            {
                return true;
            }

            Noesis.Visual? visual = at as Noesis.Visual;
            at = Noesis.VisualTreeHelper.GetParent(visual);
        }

        return false;
    }

    /// <summary>Tries the part's first control once more after the next layout.</summary>
    private sealed class FocusRetry
    {
        private readonly Noesis.FrameworkElement _part;
        private bool _armed;

        public FocusRetry(Noesis.FrameworkElement part)
        {
            _part = part;
        }

        public void Arm()
        {
            if (_armed)
            {
                return;
            }

            _armed = true;
            _part.LayoutUpdated += Retry;
        }

        private void Retry(object sender, Noesis.EventArgs e)
        {
            _part.LayoutUpdated -= Retry;
            _armed = false;
            if (_part.IsVisible)
            {
                Focusing.First(_part);
            }
        }
    }
}
