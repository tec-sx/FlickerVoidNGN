using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// A row's joints, as its <see cref="Selection"/> allows: one <see cref="Joint"/>, several <see cref="Joints"/> toggled in and out,
/// or a chain, <see cref="Joints"/> from a root down to an end. The shared joint picker chooses them (a chain's root, then its end
/// among the joints below it), or the viewport does, which <see cref="PickRequested"/> asks the tool for.
/// </summary>
public sealed partial class JointField : UserControl
{
    public static readonly StyledProperty<JointSelection> SelectionProperty = AvaloniaProperty.Register<JointField, JointSelection>(nameof(Selection));

    public static readonly StyledProperty<string?> JointProperty =
        AvaloniaProperty.Register<JointField, string?>(nameof(Joint), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<IReadOnlyList<string>?> JointsProperty =
        AvaloniaProperty.Register<JointField, IReadOnlyList<string>?>(nameof(Joints), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<string> PlaceholderProperty = AvaloniaProperty.Register<JointField, string>(nameof(Placeholder), "None");

    public static readonly StyledProperty<JointPickerViewModel?> PickerProperty = AvaloniaProperty.Register<JointField, JointPickerViewModel?>(nameof(Picker));

    public static readonly StyledProperty<bool> IsPickingProperty = AvaloniaProperty.Register<JointField, bool>(nameof(IsPicking));

    public static readonly StyledProperty<bool> CanPickInViewportProperty = AvaloniaProperty.Register<JointField, bool>(nameof(CanPickInViewport), true);

    public static readonly DirectProperty<JointField, string> ShownProperty =
        AvaloniaProperty.RegisterDirect<JointField, string>(nameof(Shown), static field => field.Shown);

    public static readonly DirectProperty<JointField, string> EndShownProperty =
        AvaloniaProperty.RegisterDirect<JointField, string>(nameof(EndShown), static field => field.EndShown);

    public static readonly DirectProperty<JointField, bool> IsChainProperty =
        AvaloniaProperty.RegisterDirect<JointField, bool>(nameof(IsChain), static field => field.IsChain);

    public static readonly DirectProperty<JointField, bool> ShowsNoteProperty =
        AvaloniaProperty.RegisterDirect<JointField, bool>(nameof(ShowsNote), static field => field.ShowsNote);

    public static readonly DirectProperty<JointField, string> NoteProperty =
        AvaloniaProperty.RegisterDirect<JointField, string>(nameof(Note), static field => field.Note);

    public static readonly DirectProperty<JointField, bool> IsEmptyProperty =
        AvaloniaProperty.RegisterDirect<JointField, bool>(nameof(IsEmpty), static field => field.IsEmpty);

    public static readonly DirectProperty<JointField, Geometry> IconProperty =
        AvaloniaProperty.RegisterDirect<JointField, Geometry>(nameof(Icon), static field => field.Icon);

    /// <summary>
    /// Raised as the crosshair is pressed or the picker's Pick in the viewport is taken: while <see cref="IsPicking"/> the handler
    /// waits for a click on a joint and calls <see cref="Pick"/>, else it gives the pick up.
    /// </summary>
    public static readonly RoutedEvent<RoutedEventArgs> PickRequestedEvent =
        RoutedEvent.Register<JointField, RoutedEventArgs>(nameof(PickRequested), RoutingStrategies.Bubble);

    private readonly Button _choose;
    private readonly Button _end;

    /// <summary>The root a chain's viewport pick took first, waiting for its end.</summary>
    private string? _pickedRoot;

    public JointField()
    {
        AvaloniaXamlLoader.Load(this);
        _choose = this.GetControl<Button>("ChooseButton");
        _end = this.GetControl<Button>("EndButton");
    }

    public event EventHandler<RoutedEventArgs>? PickRequested
    {
        add => AddHandler(PickRequestedEvent, value);
        remove => RemoveHandler(PickRequestedEvent, value);
    }

    /// <summary>What the field holds, set where it is used: one joint, several, or a chain.</summary>
    public JointSelection Selection
    {
        get => GetValue(SelectionProperty);
        set => SetValue(SelectionProperty, value);
    }

    /// <summary>The single joint, or null.</summary>
    public string? Joint
    {
        get => GetValue(JointProperty);
        set => SetValue(JointProperty, value);
    }

    /// <summary>The joints chosen, or the chain's from its root down to its end (a chain given only its root and end is shown so too).</summary>
    public IReadOnlyList<string>? Joints
    {
        get => GetValue(JointsProperty);
        set => SetValue(JointsProperty, value);
    }

    /// <summary>What the field shows while it holds no joint.</summary>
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

    /// <summary>Whether the field offers the viewport pick, where a viewport shows the character's joints.</summary>
    public bool CanPickInViewport
    {
        get => GetValue(CanPickInViewportProperty);
        set => SetValue(CanPickInViewportProperty, value);
    }

    /// <summary>The joint, the joints by name, or a chain's root.</summary>
    public string Shown
    {
        get
        {
            IReadOnlyList<string> held = Held;
            if (held.Count == 0)
            {
                return Placeholder;
            }

            if (IsChain)
            {
                return held[0];
            }

            return string.Join(", ", held);
        }
    }

    /// <summary>Whether the field holds a chain, shown as its root over its end.</summary>
    public bool IsChain => Selection == JointSelection.Chain;

    /// <summary>A chain's end, under its root, or the placeholder.</summary>
    public string EndShown
    {
        get
        {
            IReadOnlyList<string> held = Held;
            return held.Count > 0 ? held[^1] : Placeholder;
        }
    }

    /// <summary>Whether the first button tells the count: for several joints; a chain tells it beside its end.</summary>
    public bool ShowsNote => !IsChain && Note.Length > 0;

    /// <summary>How many joints several or a chain hold, when more than one.</summary>
    public string Note
    {
        get
        {
            if (Selection == JointSelection.Single)
            {
                return "";
            }

            IReadOnlyList<string> held = Held;
            int count = held.Count;
            if (Selection == JointSelection.Chain && count > 1 && Picker is { } picker)
            {
                IReadOnlyList<string> chain = picker.FindChain(held[0], held[^1]);
                count = Math.Max(count, chain.Count);
            }

            return count > 1 ? $"{count} joints" : "";
        }
    }

    public bool IsEmpty => Held.Count == 0;

    public Geometry Icon
    {
        get
        {
            switch (Selection)
            {
                case JointSelection.Several:
                    return LucideIcons.List;
                case JointSelection.Chain:
                    return LucideIcons.Link;
                default:
                    return LucideIcons.Bone;
            }
        }
    }

    /// <summary>The joints the field holds, whatever its selection.</summary>
    private IReadOnlyList<string> Held
    {
        get
        {
            if (Selection != JointSelection.Single)
            {
                return Joints ?? [];
            }

            return string.IsNullOrEmpty(Joint) ? [] : [Joint];
        }
    }

    /// <summary>
    /// Takes the joint picked in the viewport, or none when the pick was given up: a chain's first pick is its root and the wait goes
    /// on for its end (picked below the root, or above it the other way round).
    /// </summary>
    public void Pick(string? joint)
    {
        IsPicking = false;
        if (joint is null)
        {
            _pickedRoot = null;
            return;
        }

        switch (Selection)
        {
            case JointSelection.Several:
                Toggle(joint);
                break;
            case JointSelection.Chain:
                PickChain(joint);
                break;
            default:
                Joint = joint;
                break;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == JointProperty || change.Property == JointsProperty || change.Property == PlaceholderProperty
            || change.Property == SelectionProperty || change.Property == PickerProperty)
        {
            RaisePropertyChanged(ShownProperty, "", Shown);
            RaisePropertyChanged(EndShownProperty, "", EndShown);
            RaisePropertyChanged(IsChainProperty, false, IsChain);
            RaisePropertyChanged(NoteProperty, "", Note);
            RaisePropertyChanged(ShowsNoteProperty, false, ShowsNote);
            RaisePropertyChanged(IsEmptyProperty, false, IsEmpty);
            RaisePropertyChanged(IconProperty, LucideIcons.Bone, Icon);
        }
    }

    private void PickChain(string joint)
    {
        if (_pickedRoot is not { } root)
        {
            _pickedRoot = joint;
            IsPicking = true;
            RequestPick();
            return;
        }

        _pickedRoot = null;
        IReadOnlyList<string> chain = FindChain(root, joint);
        if (chain.Count == 0)
        {
            chain = FindChain(joint, root);
        }

        if (chain.Count > 0)
        {
            Joints = chain;
        }
    }

    private IReadOnlyList<string> FindChain(string root, string end)
    {
        if (Picker is { } picker)
        {
            return picker.FindChain(root, end);
        }

        return root == end ? [root] : [root, end];
    }

    private void Toggle(string joint)
    {
        List<string> joints = [.. Joints ?? []];
        if (!joints.Remove(joint))
        {
            joints.Add(joint);
        }

        Joints = joints;
    }

    /// <summary>Takes the joint chosen in the picker: one closes it, several stay open to toggle more, a chain's root goes on to its end.</summary>
    private void HandlePickerTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not JointPickerView { Picked: string joint })
        {
            return;
        }

        switch (Selection)
        {
            case JointSelection.Several:
                Toggle(joint);
                Picker?.Mark(Joints ?? [], JointPickerViewModel.ChosenMark);
                break;
            case JointSelection.Chain:
                ChooseInChain(joint);
                break;
            default:
                HideFlyouts();
                Joint = joint;
                break;
        }
    }

    /// <summary>A chain's root keeps the end where it is still below it; its end makes the chain and closes the picker.</summary>
    private void ChooseInChain(string joint)
    {
        if (Picker is not { } picker)
        {
            return;
        }

        if (picker.ChainRoot is not { } root)
        {
            IReadOnlyList<string> held = Held;
            picker.ChainRoot = joint;
            if (held.Count > 0)
            {
                IReadOnlyList<string> kept = picker.FindChain(joint, held[^1]);
                if (kept.Count > 0)
                {
                    Joints = kept;
                    picker.Mark(kept, JointPickerViewModel.ChainMark);
                }
            }

            return;
        }

        IReadOnlyList<string> chain = picker.FindChain(root, joint);
        if (chain.Count > 0)
        {
            HideFlyouts();
            Joints = chain;
        }
    }

    private void HandlePickInViewport(object? sender, RoutedEventArgs e)
    {
        HideFlyouts();
        _pickedRoot = Selection == JointSelection.Chain ? Picker?.ChainRoot : null;
        IsPicking = true;
        RequestPick();
    }

    /// <summary>Asks for a pick as the crosshair is pressed, or gives it up as it is pressed again.</summary>
    private void HandlePickClick(object? sender, RoutedEventArgs e)
    {
        _pickedRoot = null;
        RequestPick();
    }

    /// <summary>Opens the picker on what the field holds: a chain's at its root.</summary>
    private void HandleChooseClick(object? sender, RoutedEventArgs e) => Picker?.Open(Selection, Held);

    /// <summary>Opens the picker on a chain's end, among the joints below its root.</summary>
    private void HandleEndClick(object? sender, RoutedEventArgs e)
    {
        Picker?.Open(Selection, Held);
        Picker?.ChooseEndStepCommand.Execute(null);
    }

    private void HideFlyouts()
    {
        _choose.Flyout?.Hide();
        _end.Flyout?.Hide();
    }

    private void RequestPick()
    {
        RoutedEventArgs request = new(PickRequestedEvent, this);
        RaiseEvent(request);
    }
}
