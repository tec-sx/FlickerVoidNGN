using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// Shows the <see cref="JointPickerViewModel"/>, afresh each time it opens; a joint clicked is <see cref="Picked"/> as the tap goes
/// on to whoever holds the picker, and with <see cref="CanPickInViewport"/> the picker offers to pick in the viewport instead
/// (Enter in the search), raising <see cref="PickInViewport"/>.
/// </summary>
public sealed partial class JointPickerView : UserControl
{
    public static readonly RoutedEvent<RoutedEventArgs> PickInViewportEvent =
        RoutedEvent.Register<JointPickerView, RoutedEventArgs>(nameof(PickInViewport), RoutingStrategies.Bubble);

    public static readonly StyledProperty<bool> CanPickInViewportProperty = AvaloniaProperty.Register<JointPickerView, bool>(nameof(CanPickInViewport));

    public JointPickerView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>Raised as Pick in the viewport is taken.</summary>
    public event EventHandler<RoutedEventArgs>? PickInViewport
    {
        add => AddHandler(PickInViewportEvent, value);
        remove => RemoveHandler(PickInViewportEvent, value);
    }

    /// <summary>Whether the picker offers to pick in the viewport.</summary>
    public bool CanPickInViewport
    {
        get => GetValue(CanPickInViewportProperty);
        set => SetValue(CanPickInViewportProperty, value);
    }

    /// <summary>The joint clicked last, or null.</summary>
    public string? Picked { get; private set; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Picked = null;
        (DataContext as JointPickerViewModel)?.Reset();
        this.GetControl<TextBox>("Search").Focus();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        (DataContext as JointPickerViewModel)?.Close();
    }

    private void HandleJointTapped(object? sender, TappedEventArgs e)
    {
        Picked = (sender as ListBox)?.SelectedItem is JointPickerRow row ? row.Name : null;
    }

    private void HandleSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && CanPickInViewport)
        {
            RaisePickInViewport();
            e.Handled = true;
        }
    }

    private void HandlePickInViewportClick(object? sender, RoutedEventArgs e) => RaisePickInViewport();

    private void RaisePickInViewport()
    {
        RoutedEventArgs pick = new(PickInViewportEvent, this);
        RaiseEvent(pick);
    }
}
