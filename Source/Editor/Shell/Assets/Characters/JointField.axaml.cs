using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// A joint row's value: the joint (<see cref="Placeholder"/> for none), chosen in the shared joint picker or picked in the viewport,
/// which <see cref="PickRequested"/> asks the tool for; a list's field toggles the joint picked in or out instead of replacing it.
/// </summary>
public sealed partial class JointField : UserControl
{
    public static readonly StyledProperty<string?> JointProperty =
        AvaloniaProperty.Register<JointField, string?>(nameof(Joint), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<string> PlaceholderProperty = AvaloniaProperty.Register<JointField, string>(nameof(Placeholder), "None");

    public static readonly StyledProperty<JointPickerViewModel?> PickerProperty = AvaloniaProperty.Register<JointField, JointPickerViewModel?>(nameof(Picker));

    public static readonly StyledProperty<bool> IsPickingProperty = AvaloniaProperty.Register<JointField, bool>(nameof(IsPicking));

    public static readonly StyledProperty<IReadOnlyList<string>?> MarkedProperty = AvaloniaProperty.Register<JointField, IReadOnlyList<string>?>(nameof(Marked));

    public static readonly DirectProperty<JointField, string> ShownProperty =
        AvaloniaProperty.RegisterDirect<JointField, string>(nameof(Shown), static field => field.Shown);

    public static readonly DirectProperty<JointField, bool> IsEmptyProperty =
        AvaloniaProperty.RegisterDirect<JointField, bool>(nameof(IsEmpty), static field => field.IsEmpty);

    /// <summary>
    /// Raised as the crosshair is pressed or the picker's Pick in the viewport is taken: while <see cref="IsPicking"/> the handler
    /// waits for a click on a joint and calls <see cref="Pick"/>, else it gives the pick up.
    /// </summary>
    public static readonly RoutedEvent<RoutedEventArgs> PickRequestedEvent =
        RoutedEvent.Register<JointField, RoutedEventArgs>(nameof(PickRequested), RoutingStrategies.Bubble);

    /// <summary>Raised with the joint chosen, for a list's field whose joints the handler adds or takes out.</summary>
    public static readonly RoutedEvent<RoutedEventArgs> ChosenEvent =
        RoutedEvent.Register<JointField, RoutedEventArgs>(nameof(Chosen), RoutingStrategies.Bubble);

    private readonly Button _choose;

    public JointField()
    {
        AvaloniaXamlLoader.Load(this);
        _choose = this.GetControl<Button>("ChooseButton");
    }

    public event EventHandler<RoutedEventArgs>? PickRequested
    {
        add => AddHandler(PickRequestedEvent, value);
        remove => RemoveHandler(PickRequestedEvent, value);
    }

    public event EventHandler<RoutedEventArgs>? Chosen
    {
        add => AddHandler(ChosenEvent, value);
        remove => RemoveHandler(ChosenEvent, value);
    }

    public string? Joint
    {
        get => GetValue(JointProperty);
        set => SetValue(JointProperty, value);
    }

    /// <summary>What the field shows while it names no joint.</summary>
    public string Placeholder
    {
        get => GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public JointPickerViewModel? Picker
    {
        get => GetValue(PickerProperty);
        set => SetValue(PickerProperty, value);
    }

    /// <summary>Whether the viewport is waiting for a click on a joint for this field.</summary>
    public bool IsPicking
    {
        get => GetValue(IsPickingProperty);
        set => SetValue(IsPickingProperty, value);
    }

    /// <summary>The joints a list's field holds, which the picker marks; null marks the field's own joint.</summary>
    public IReadOnlyList<string>? Marked
    {
        get => GetValue(MarkedProperty);
        set => SetValue(MarkedProperty, value);
    }

    /// <summary>The joint chosen last, for <see cref="Chosen"/>'s handler.</summary>
    public string? Last { get; private set; }

    public string Shown => string.IsNullOrEmpty(Joint) ? Placeholder : Joint;

    public bool IsEmpty => string.IsNullOrEmpty(Joint);

    /// <summary>Takes the joint picked in the viewport, or none when the pick was given up.</summary>
    public void Pick(string? joint)
    {
        IsPicking = false;
        if (joint is not null)
        {
            Choose(joint);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == JointProperty || change.Property == PlaceholderProperty)
        {
            RaisePropertyChanged(ShownProperty, "", Shown);
            RaisePropertyChanged(IsEmptyProperty, false, IsEmpty);
        }
    }

    private void Choose(string joint)
    {
        Last = joint;
        RoutedEventArgs chosen = new(ChosenEvent, this);
        RaiseEvent(chosen);
        if (!chosen.Handled)
        {
            Joint = joint;
        }
    }

    private void HandlePickerTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not JointPickerView { Picked: string joint })
        {
            return;
        }

        _choose.Flyout?.Hide();
        Choose(joint);
    }

    private void HandlePickInViewport(object? sender, RoutedEventArgs e)
    {
        _choose.Flyout?.Hide();
        IsPicking = true;
        RequestPick();
    }

    /// <summary>Asks for a pick as the crosshair is pressed, or gives it up as it is pressed again.</summary>
    private void HandlePickClick(object? sender, RoutedEventArgs e) => RequestPick();

    /// <summary>Marks the field's joint in the picker as it opens.</summary>
    private void HandleChooseClick(object? sender, RoutedEventArgs e)
    {
        IReadOnlyList<string> marked = Marked ?? (IsEmpty ? [] : [Joint!]);
        Picker?.Mark(marked, JointPickerViewModel.ChosenMark);
    }

    private void RequestPick()
    {
        RoutedEventArgs request = new(PickRequestedEvent, this);
        RaiseEvent(request);
    }
}
