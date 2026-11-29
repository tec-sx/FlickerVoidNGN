using System.ComponentModel;
using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using FlickerVoid.Editor.Controls;
using FlickerVoid.Editor.Core.Music;

namespace FlickerVoid.Editor.Music;

/// <summary>
/// The arrangement's playhead, laid over its <see cref="MusicLanes"/>: the accent line at the position and the chip that says it.
/// It is all that is drawn again while the music plays, with its pen, brushes and text kept between frames.
/// </summary>
public sealed class MusicPlayhead : Control
{
    public static readonly StyledProperty<MusicEditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<MusicPlayhead, MusicEditorViewModel?>(nameof(Editor));

    private const double ChipTop = 3;
    private const double ChipHeight = 17;
    private const double ChipPadding = 5;
    private const double TextSize = 10.5;

    private MusicEditorViewModel? _watched;
    private IBrush? _accent;
    private IBrush? _ink;
    private Pen? _line;
    private FormattedText? _label;
    private string? _labelText;

    static MusicPlayhead()
    {
        AffectsRender<MusicPlayhead>(EditorProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<MusicPlayhead>(false);
    }

    public MusicPlayhead()
    {
        ActualThemeVariantChanged += HandleThemeChanged;
    }

    public MusicEditorViewModel? Editor
    {
        get => GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Where the line is drawn, from the left of the lanes.</summary>
    public double LineX => (Editor?.Playhead ?? 0) * (Editor?.BarWidth ?? MusicLayout.DefaultBarWidth);

    public override void Render(DrawingContext context)
    {
        if (Editor is not { } editor)
        {
            return;
        }

        _accent ??= ThemeColors.Brush(this, "EditorAccentBrush");
        _ink ??= ThemeColors.Brush(this, "EditorAccentInkBrush");
        _line ??= new Pen(_accent, 1.5);
        string position = editor.PositionText;
        if (_label is null || _labelText != position)
        {
            _labelText = position;
            _label = new FormattedText(position, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, TextSize, _ink);
        }

        double x = LineX;
        context.DrawLine(_line, new Point(x, 0), new Point(x, Bounds.Height));
        Rect chip = new(x - 2, ChipTop, _label.Width + (ChipPadding * 2), ChipHeight);
        context.DrawRectangle(_accent, null, chip, 3, 3);
        context.DrawText(_label, new Point(chip.X + ChipPadding, chip.Y + 2));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != EditorProperty)
        {
            return;
        }

        _watched?.PropertyChanged -= HandleEditorChanged;
        _watched = Editor;
        _watched?.PropertyChanged += HandleEditorChanged;
    }

    private void HandleEditorChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(MusicEditorViewModel.Playhead) or nameof(MusicEditorViewModel.BarWidth) or nameof(MusicEditorViewModel.PositionText))
        {
            InvalidateVisual();
        }
    }

    private void HandleThemeChanged(object? sender, EventArgs args)
    {
        _accent = null;
        _ink = null;
        _line = null;
        _label = null;
        InvalidateVisual();
    }
}
