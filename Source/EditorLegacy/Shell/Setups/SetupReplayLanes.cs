using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Core.Setups.Live;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>
/// The replay's rows (board 11): a title column, the seconds before now along a ruler, each machine's states as bars, the tags held
/// as stacked bars, parameters as curves, and the cursor at the replay's time, which a press or drag on the rows moves.
/// </summary>
public sealed class SetupReplayLanes : Control
{
    public static readonly StyledProperty<IReadOnlyList<ReplayLane>?> LanesProperty =
        AvaloniaProperty.Register<SetupReplayLanes, IReadOnlyList<ReplayLane>?>(nameof(Lanes));

    public static readonly StyledProperty<float> KeepsProperty = AvaloniaProperty.Register<SetupReplayLanes, float>(nameof(Keeps), 10);

    public static readonly StyledProperty<float> AgoProperty =
        AvaloniaProperty.Register<SetupReplayLanes, float>(nameof(Ago), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<string> CharacterProperty = AvaloniaProperty.Register<SetupReplayLanes, string>(nameof(Character), "");

    private const double TitleWidth = 220;
    private const double RulerHeight = 22;
    private const double MachineHeight = 26;
    private const double TagHeight = 18;
    private const double CurveHeight = 34;

    private IBrush _text = Brushes.White;
    private IBrush _muted = Brushes.Gray;
    private IPen _line = new Pen(Brushes.Gray);
    private IBrush _machineFill = Brushes.Black;
    private IPen _machineLine = new Pen(Brushes.Gray);
    private IPen _machineShown = new Pen(Brushes.White);
    private IBrush _tagFill = Brushes.Black;
    private IPen _tagLine = new Pen(Brushes.Gray);
    private IPen _curve = new Pen(Brushes.Green);
    private IBrush _cursor = Brushes.Orange;
    private IBrush _cursorInk = Brushes.Black;
    private bool _scrubbing;

    static SetupReplayLanes()
    {
        AffectsRender<SetupReplayLanes>(LanesProperty, KeepsProperty, AgoProperty, CharacterProperty);
        AffectsMeasure<SetupReplayLanes>(LanesProperty);
        ClipToBoundsProperty.OverrideDefaultValue<SetupReplayLanes>(true);
    }

    public IReadOnlyList<ReplayLane>? Lanes
    {
        get => GetValue(LanesProperty);
        set => SetValue(LanesProperty, value);
    }

    public float Keeps
    {
        get => GetValue(KeepsProperty);
        set => SetValue(KeepsProperty, value);
    }

    public float Ago
    {
        get => GetValue(AgoProperty);
        set => SetValue(AgoProperty, value);
    }

    public string Character
    {
        get => GetValue(CharacterProperty);
        set => SetValue(CharacterProperty, value);
    }

    private double LaneWidth => Math.Max(1, Bounds.Width - TitleWidth);

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = RulerHeight;
        foreach (ReplayLane lane in Lanes ?? [])
        {
            height += HeightOf(lane);
        }

        return new Size(0, height);
    }

    public override void Render(DrawingContext context)
    {
        TakeColors();
        IBrush titleBack = ThemeColors.Brush(this, "EditorFrameBrush");
        context.FillRectangle(titleBack, new Rect(0, 0, TitleWidth, Bounds.Height));
        context.DrawLine(_line, new Point(TitleWidth, 0), new Point(TitleWidth, Bounds.Height));
        DrawRuler(context);
        double y = RulerHeight;
        foreach (ReplayLane lane in Lanes ?? [])
        {
            double height = HeightOf(lane);
            DrawTitle(context, lane, y, height);
            switch (lane.Kind)
            {
                case ReplayLaneKind.Machine:
                    DrawMachine(context, lane, y, height);
                    break;
                case ReplayLaneKind.Tags:
                    DrawTags(context, lane, y);
                    break;
                default:
                    DrawCurve(context, lane, y, height);
                    break;
            }

            context.DrawLine(_line, new Point(0, y + height), new Point(Bounds.Width, y + height));
            y += height;
        }

        DrawCursor(context);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Point point = e.GetPosition(this);
        if (point.X < TitleWidth || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _scrubbing = true;
        e.Pointer.Capture(this);
        ScrubTo(point.X);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_scrubbing)
        {
            ScrubTo(e.GetPosition(this).X);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_scrubbing)
        {
            _scrubbing = false;
            e.Pointer.Capture(null);
        }
    }

    /// <summary>The theme's colours: the machines' in the loop states' teal, the tags' in the tag states' violet, the curves' in the live green.</summary>
    private void TakeColors()
    {
        _text = ThemeColors.Brush(this, "EditorTextBrush");
        _muted = ThemeColors.Brush(this, "EditorHintBrush");
        _line = new Pen(ThemeColors.Brush(this, "EditorLineBrush"), 1);
        _machineFill = ThemeColors.Brush(this, "FlowSetupLoopHeaderBrush");
        _machineLine = new Pen(ThemeColors.Brush(this, "FlowSetupLoopIconBrush"), 1);
        _machineShown = new Pen(_text, 1.5);
        _tagFill = ThemeColors.Brush(this, "FlowSetupTagHeaderBrush");
        _tagLine = new Pen(ThemeColors.Brush(this, "FlowSetupTagIconBrush"), 1);
        _curve = new Pen(ThemeColors.Brush(this, "EditorPlayBrush"), 1.5);
        _cursor = ThemeColors.Brush(this, "EditorAccentBrush");
        _cursorInk = ThemeColors.Brush(this, "EditorAccentInkBrush");
    }

    private static double HeightOf(ReplayLane lane)
    {
        if (lane.Kind == ReplayLaneKind.Machine)
        {
            return MachineHeight;
        }

        if (lane.Kind == ReplayLaneKind.Curve)
        {
            return CurveHeight;
        }

        int rows = Math.Max(1, lane.Segments.Select(static segment => segment.Text).Distinct().Count());
        return (rows * TagHeight) + 6;
    }

    private void ScrubTo(double x)
    {
        float ago = (float)(((x - TitleWidth) / LaneWidth * Keeps) - Keeps);
        Ago = Math.Clamp(ago, -Keeps, 0);
    }

    private double ToX(float ago) => TitleWidth + ((ago + Keeps) / Keeps * LaneWidth);

    private void DrawRuler(DrawingContext context)
    {
        DrawIcon(context, LucideIcons.Person, new Point(9, 4), _muted);
        DrawText(context, Character, new Point(28, 4), _text, 12, FontWeight.SemiBold);
        FormattedText seconds = Text("seconds", _muted, 11, FontWeight.Normal);
        context.DrawText(seconds, new Point(28 + Measure(Character, 12) + 8, 5));
        int whole = (int)MathF.Ceiling(Keeps);
        for (int second = whole; second >= 1; second--)
        {
            double x = ToX(-second);
            context.DrawLine(_line, new Point(x, RulerHeight - 6), new Point(x, RulerHeight));
            DrawText(context, $"-{second}", new Point(x + 4, 4), _muted, 11, FontWeight.Normal);
        }

        context.DrawLine(_line, new Point(TitleWidth, RulerHeight), new Point(Bounds.Width, RulerHeight));
    }

    private void DrawTitle(DrawingContext context, ReplayLane lane, double y, double height)
    {
        double middle = y + (height / 2) - 8;
        (Geometry icon, IBrush ink) = lane.Kind switch
        {
            ReplayLaneKind.Machine => (LucideIcons.Play, _machineLine.Brush!),
            ReplayLaneKind.Tags => (LucideIcons.Tag, _tagLine.Brush!),
            _ => (LucideIcons.Activity, _curve.Brush!),
        };
        context.FillRectangle(ink, new Rect(0, y + 1, 2, height - 1));
        DrawIcon(context, icon, new Point(9, middle + 1), ink);
        DrawText(context, lane.Title, new Point(28, middle), _text, 12, FontWeight.SemiBold);
        FormattedText note = Text(lane.Note, _muted, 11, FontWeight.Normal);
        context.DrawText(note, new Point(TitleWidth - 10 - note.Width, middle + 1));
    }

    private void DrawMachine(DrawingContext context, ReplayLane lane, double y, double height)
    {
        foreach (ReplaySegment segment in lane.Segments)
        {
            Rect bar = Bar(segment, y + 4, height - 8);
            bool shown = segment.From <= Ago && Ago <= segment.To;
            context.DrawRectangle(_machineFill, shown ? _machineShown : _machineLine, bar, 2, 2);
            DrawClipped(context, segment.Text, bar);
        }
    }

    private void DrawTags(DrawingContext context, ReplayLane lane, double y)
    {
        List<string> rows = [.. lane.Segments.Select(static segment => segment.Text).Distinct()];
        foreach (ReplaySegment segment in lane.Segments)
        {
            int row = rows.IndexOf(segment.Text);
            Rect bar = Bar(segment, y + 3 + (row * TagHeight), TagHeight - 3);
            context.DrawRectangle(_tagFill, _tagLine, bar, 2, 2);
            DrawClipped(context, segment.Text, bar);
        }
    }

    private void DrawCurve(DrawingContext context, ReplayLane lane, double y, double height)
    {
        if (lane.Points.Count < 2)
        {
            return;
        }

        float low = lane.Lowest;
        float span = MathF.Max(lane.Highest - low, 1e-3f);
        StreamGeometry curve = new();
        using (StreamGeometryContext path = curve.Open())
        {
            for (int index = 0; index < lane.Points.Count; index++)
            {
                (float time, float value) = lane.Points[index];
                double share = (value - low) / span;
                Point at = new(ToX(time), y + height - 4 - (share * (height - 8)));
                if (index == 0)
                {
                    path.BeginFigure(at, false);
                }
                else
                {
                    path.LineTo(at);
                }
            }

            path.EndFigure(false);
        }

        context.DrawGeometry(null, _curve, curve);
    }

    private void DrawCursor(DrawingContext context)
    {
        double x = ToX(Ago);
        context.DrawLine(new Pen(_cursor, 1), new Point(x, RulerHeight), new Point(x, Bounds.Height));
        string label = Ago.ToString("0.0", CultureInfo.InvariantCulture);
        FormattedText text = Text(label, _cursorInk, 11, FontWeight.SemiBold);
        double width = text.Width + 10;
        double left = Math.Clamp(x - (width / 2), TitleWidth, Math.Max(TitleWidth, Bounds.Width - width));
        Rect box = new(left, 3, width, 16);
        context.DrawRectangle(_cursor, null, box, 3, 3);
        context.DrawText(text, new Point(box.X + 5, box.Y + 1));
    }

    private Rect Bar(ReplaySegment segment, double top, double height)
    {
        double left = Math.Max(TitleWidth, ToX(segment.From));
        double right = Math.Max(left + 2, ToX(segment.To));
        return new Rect(left, top, right - left, height);
    }

    private void DrawClipped(DrawingContext context, string text, Rect bar)
    {
        if (bar.Width < 24)
        {
            return;
        }

        FormattedText formatted = Text(text, _text, 11, FontWeight.Normal);
        formatted.MaxTextWidth = bar.Width - 10;
        formatted.MaxLineCount = 1;
        formatted.Trimming = TextTrimming.CharacterEllipsis;
        using (context.PushClip(bar))
        {
            context.DrawText(formatted, new Point(bar.X + 6, bar.Y + ((bar.Height - formatted.Height) / 2)));
        }
    }

    /// <summary>Strokes a 24 by 24 outline icon at 13 pixels, its top left at the point.</summary>
    private static void DrawIcon(DrawingContext context, Geometry icon, Point at, IBrush brush)
    {
        const double Size = 13;
        Matrix place = Matrix.CreateScale(Size / 24, Size / 24) * Matrix.CreateTranslation(at.X, at.Y);
        using (context.PushTransform(place))
        {
            Pen pen = new(brush, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            context.DrawGeometry(null, pen, icon);
        }
    }

    private static void DrawText(DrawingContext context, string text, Point at, IBrush brush, double size, FontWeight weight)
    {
        FormattedText formatted = Text(text, brush, size, weight);
        context.DrawText(formatted, at);
    }

    private double Measure(string text, double size) => Text(text, _text, size, FontWeight.SemiBold).Width;

    private static FormattedText Text(string text, IBrush brush, double size, FontWeight weight)
    {
        Typeface typeface = new(FontFamily.Default, FontStyle.Normal, weight);
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, brush);
    }
}
