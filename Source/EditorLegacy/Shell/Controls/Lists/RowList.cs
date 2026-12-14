using System.Windows.Input;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace FlickerVoid.EditorLegacy.Controls.Lists;

/// <summary>
/// A list in a panel (rule R29): its rows on a well a shade darker than the panel, so they stand apart from the settings around them,
/// and the button adding a row at the well's foot. Its rows are chosen like a list box's, or, when it is not
/// <see cref="IsSelectable"/>, are rows of values (a joint with its share, a level with its distance) that edit in place.
/// </summary>
[TemplatePart(AddPart, typeof(Button))]
[PseudoClasses(FilledClass, ValuesClass)]
public class RowList : ListBox
{
    public static readonly StyledProperty<string?> AddTextProperty = AvaloniaProperty.Register<RowList, string?>(nameof(AddText));

    public static readonly StyledProperty<ICommand?> AddCommandProperty = AvaloniaProperty.Register<RowList, ICommand?>(nameof(AddCommand));

    public static readonly StyledProperty<FlyoutBase?> AddFlyoutProperty = AvaloniaProperty.Register<RowList, FlyoutBase?>(nameof(AddFlyout));

    public static readonly StyledProperty<object?> HeaderProperty = AvaloniaProperty.Register<RowList, object?>(nameof(Header));

    public static readonly StyledProperty<bool> IsSelectableProperty = AvaloniaProperty.Register<RowList, bool>(nameof(IsSelectable), true);

    public static readonly RoutedEvent<RoutedEventArgs> AddClickEvent =
        RoutedEvent.Register<RowList, RoutedEventArgs>(nameof(AddClick), RoutingStrategies.Bubble);

    /// <summary>The class a row of values takes, which shows no hover or choice.</summary>
    public const string ValueRowClass = "value";

    private const string AddPart = "PART_Add";

    private const string FilledClass = ":filled";

    private const string ValuesClass = ":values";

    private Button? _add;

    public RowList()
    {
        UpdateClasses();
    }

    /// <summary>Told when the well's add button is clicked, before its flyout opens.</summary>
    public event EventHandler<RoutedEventArgs>? AddClick
    {
        add => AddHandler(AddClickEvent, value);
        remove => RemoveHandler(AddClickEvent, value);
    }

    /// <summary>The add button's text, such as <c>Add limb</c>; without one the well has no add button.</summary>
    public string? AddText
    {
        get => GetValue(AddTextProperty);
        set => SetValue(AddTextProperty, value);
    }

    public ICommand? AddCommand
    {
        get => GetValue(AddCommandProperty);
        set => SetValue(AddCommandProperty, value);
    }

    /// <summary>What the add button opens, such as a joint picker.</summary>
    public FlyoutBase? AddFlyout
    {
        get => GetValue(AddFlyoutProperty);
        set => SetValue(AddFlyoutProperty, value);
    }

    /// <summary>What heads the rows, such as the names of their columns; none by default.</summary>
    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    /// <summary>Whether a click chooses a row; false for rows of values.</summary>
    public bool IsSelectable
    {
        get => GetValue(IsSelectableProperty);
        set => SetValue(IsSelectableProperty, value);
    }

    /// <summary>The add button in the well's foot, null before the template is applied.</summary>
    public Button? AddButton => _add;

    protected override Type StyleKeyOverride => typeof(RowList);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_add is not null)
        {
            _add.Click -= HandleAddClick;
        }

        _add = e.NameScope.Find<Button>(AddPart);
        if (_add is not null)
        {
            _add.Click += HandleAddClick;
        }
    }

    protected override void PrepareContainerForItemOverride(Control container, object? item, int index)
    {
        base.PrepareContainerForItemOverride(container, item, index);
        container.Classes.Set(ValueRowClass, !IsSelectable);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemCountProperty || change.Property == IsSelectableProperty)
        {
            UpdateClasses();
        }

        if (change.Property == SelectedItemProperty && !IsSelectable && change.NewValue is not null)
        {
            SelectedItem = null;
        }
    }

    private void HandleAddClick(object? sender, RoutedEventArgs e) => RaiseEvent(new RoutedEventArgs(AddClickEvent, this));

    private void UpdateClasses()
    {
        PseudoClasses.Set(FilledClass, ItemCount > 0);
        PseudoClasses.Set(ValuesClass, !IsSelectable);
    }
}
