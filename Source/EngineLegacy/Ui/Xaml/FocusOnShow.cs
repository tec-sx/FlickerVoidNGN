namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>
/// Set on a part of a view that comes and goes over the rest, such as a question or a menu: when it shows, or is added showing, the
/// first control in it takes the keyboard focus, and when it hides or is removed the focus goes back to where it was.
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

    public static bool GetIsEnabled(Noesis.DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(Noesis.DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(Noesis.DependencyObject element, Noesis.DependencyPropertyChangedEventArgs change)
    {
        if (element is not Noesis.FrameworkElement part)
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
        Noesis.UIElement? focused = part.Keyboard?.FocusedElement;
        if (focused is not null && !IsInside(focused, part))
        {
            part.SetValue(ReturnToProperty, focused);
        }

        if (Focusing.First(part))
        {
            return;
        }

        // Its controls count as shown only after the layout that follows, so they are tried once more then.
        void Retry(object sender, Noesis.EventArgs e)
        {
            part.LayoutUpdated -= Retry;
            if (part.IsVisible)
            {
                Focusing.First(part);
            }
        }

        part.LayoutUpdated += Retry;
    }

    private static void GiveBack(Noesis.FrameworkElement part)
    {
        Noesis.UIElement? returnTo = (Noesis.UIElement?)part.GetValue(ReturnToProperty);
        part.ClearValue(ReturnToProperty);
        if (returnTo is { IsVisible: true })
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

            at = Noesis.VisualTreeHelper.GetParent(at as Noesis.Visual);
        }

        return false;
    }
}
