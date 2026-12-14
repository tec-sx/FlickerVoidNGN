using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Media.TextFormatting;

namespace FlickerVoid.EditorLegacy.Controls;

/// <summary>
/// A row of a <see cref="PanelCard"/>: a label beside its value, in a column 96 px wide or as wide as the card's longest label, so
/// the values line up. As the panel narrows the labels give way before the values do: a label is cut once its value would get
/// less than <see cref="ValueWidth"/>, and reads whole in its tooltip. A value that holds rows of its own goes under its label,
/// indented.
/// </summary>
[PseudoClasses(NestedClass)]
[TemplatePart(LabelPart, typeof(TextBlock))]
public class PanelRow : ContentControl
{
    /// <summary>The label column's width in a card of short labels, and the least it ever is.</summary>
    public const double LabelColumn = 96;

    /// <summary>What a value keeps as the panel narrows: its width beside the longest label at the side panel's default width.</summary>
    public const double ValueWidth = 124;

    /// <summary>The narrowest a label is cut to, so a value keeps its width in the narrowest side panel.</summary>
    public const double ShortestLabel = 64;

    public static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<PanelRow, string?>(nameof(Label));

    public static readonly StyledProperty<bool> IsNestedProperty = AvaloniaProperty.Register<PanelRow, bool>(nameof(IsNested));

    public static readonly StyledProperty<bool> IsChangedProperty = AvaloniaProperty.Register<PanelRow, bool>(nameof(IsChanged));

    private const string NestedClass = ":nested";

    private const string ChangedClass = ":changed";

    private const string LabelPart = "PART_Label";

    private const double LongestLabel = 170;

    private TextBlock? _label;
    private ColumnDefinition? _labelColumn;

    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>Whether the value holds rows of its own (an object, a list) and so goes under the label, across the row.</summary>
    public bool IsNested
    {
        get => GetValue(IsNestedProperty);
        set => SetValue(IsNestedProperty, value);
    }

    /// <summary>Whether the value is other than its default, which an accent dot before the label marks (rule R22).</summary>
    public bool IsChanged
    {
        get => GetValue(IsChangedProperty);
        set => SetValue(IsChangedProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _label = e.NameScope.Find<TextBlock>(LabelPart);
        _labelColumn = e.NameScope.Find<Grid>("PART_Grid")?.ColumnDefinitions[0];
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsNestedProperty)
        {
            PseudoClasses.Set(NestedClass, IsNested);
        }

        if (change.Property == IsChangedProperty)
        {
            PseudoClasses.Set(ChangedClass, IsChanged);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (_label is not null)
        {
            double gap = _label.Margin.Left + _label.Margin.Right;
            double room = availableSize.Width - ValueWidth - gap;
            double width = Math.Clamp(room, ShortestLabel, LongestLabel);
            // Set only when it changes: each change measures the row again, and every row of every panel is measured often.
            if (_label.MaxWidth != width)
            {
                _label.MaxWidth = width;
            }

            // The column keeps its 96 px until the panel is too narrow for it beside a value's width.
            double column = Math.Min(LabelColumn, width + gap);
            if (_labelColumn is not null && _labelColumn.MinWidth != column)
            {
                _labelColumn.MinWidth = column;
            }
        }

        return base.MeasureOverride(availableSize);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Size size = base.ArrangeOverride(finalSize);
        if (_label is not null)
        {
            bool cut = false;
            foreach (TextLine line in _label.TextLayout.TextLines)
            {
                cut |= line.HasCollapsed;
            }

            string? whole = cut ? Label : null;
            if (!Equals(ToolTip.GetTip(_label), whole))
            {
                ToolTip.SetTip(_label, whole);
            }
        }

        return size;
    }
}
