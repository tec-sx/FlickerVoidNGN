using System.ComponentModel;
using System.Globalization;
using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

using Avalonia.Controls.Primitives;

using Straylight.Editor.Assets.Characters;
using Straylight.Editor.Controls;
using Straylight.Editor.Music;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Editor.Assets.BlendSpaces;

/// <summary>
/// The blend space's graph (board 6): its first two axes with their ticks, the weight grid, the faces joining the examples, each
/// example named with its weight at the cursor, the face around the cursor filled, the fastest example played on to the top of
/// the speed range, and the cursor with its values. Dragging an example moves it in the file, one undo step when it is let go, and
/// dragging elsewhere moves the cursor; a double click on the graph picks a clip to add there, and a double click on an example asks
/// to remove it. A clip dropped from the drawer is added where it lands.
/// </summary>
public sealed class BlendSpaceGraph : Control
{
    public static readonly StyledProperty<BlendSpaceToolViewModel?> SpaceProperty = AvaloniaProperty.Register<BlendSpaceGraph, BlendSpaceToolViewModel?>(nameof(Space));

    public static readonly StyledProperty<bool> ShowFacesProperty = AvaloniaProperty.Register<BlendSpaceGraph, bool>(nameof(ShowFaces), true);

    public static readonly StyledProperty<bool> ShowGridProperty = AvaloniaProperty.Register<BlendSpaceGraph, bool>(nameof(ShowGrid), true);

    public static readonly StyledProperty<bool> ShowWeightsProperty = AvaloniaProperty.Register<BlendSpaceGraph, bool>(nameof(ShowWeights), true);

    /// <summary>The character's clips, which a double click on the graph offers to add.</summary>
    public static readonly StyledProperty<ClipPickerViewModel?> PickerProperty = AvaloniaProperty.Register<BlendSpaceGraph, ClipPickerViewModel?>(nameof(Picker));

    private Vector2 _addAt;
    private Flyout? _addFlyout;

    private const double Left = 64;
    private const double Right = 40;
    private const double Top = 48;
    private const double Bottom = 56;
    private const double ExampleRadius = 6;
    private const double PickRadius = 10;

    private static readonly DashStyle CopyDashes = new([3, 3], 0);

    // The theme's colours (rule R13), found as the graph first draws and again when the theme changes.
    private IBrush _ink = null!;
    private IBrush _faint = null!;
    private IBrush _accent = null!;
    private IBrush _accentFill = null!;
    private IBrush _ground = null!;
    private IBrush _tagBack = null!;
    private Pen _gridPen = null!;
    private Pen _axisPen = null!;
    private Pen _facePen = null!;
    private Pen _accentPen = null!;
    private Pen _examplePen = null!;
    private Pen _copyPen = null!;
    private Pen _weightGridPen = null!;
    private bool _painted;

    private int _dragged = -1;
    private Vector2 _dragPlace;
    private bool _movingCursor;

    static BlendSpaceGraph()
    {
        AffectsRender<BlendSpaceGraph>(SpaceProperty, ShowFacesProperty, ShowGridProperty, ShowWeightsProperty);
        FocusableProperty.OverrideDefaultValue<BlendSpaceGraph>(true);
        DragDrop.AllowDropProperty.OverrideDefaultValue<BlendSpaceGraph>(true);
    }

    public BlendSpaceGraph()
    {
        AddHandler(DragDrop.DragOverEvent, HandleDragOver);
        AddHandler(DragDrop.DropEvent, HandleDrop);
    }

    public BlendSpaceToolViewModel? Space
    {
        get => GetValue(SpaceProperty);
        set => SetValue(SpaceProperty, value);
    }

    public bool ShowFaces
    {
        get => GetValue(ShowFacesProperty);
        set => SetValue(ShowFacesProperty, value);
    }

    public bool ShowGrid
    {
        get => GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    public bool ShowWeights
    {
        get => GetValue(ShowWeightsProperty);
        set => SetValue(ShowWeightsProperty, value);
    }

    public ClipPickerViewModel? Picker
    {
        get => GetValue(PickerProperty);
        set => SetValue(PickerProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ThemeVariantScope.ActualThemeVariantProperty)
        {
            _painted = false;
            return;
        }

        if (change.Property != SpaceProperty)
        {
            return;
        }

        if (change.OldValue is BlendSpaceToolViewModel old)
        {
            old.PropertyChanged -= HandleSpaceChanged;
        }

        if (change.NewValue is BlendSpaceToolViewModel space)
        {
            space.PropertyChanged += HandleSpaceChanged;
        }
    }

    public override void Render(DrawingContext context)
    {
        Paint();
        Rect bounds = new(Bounds.Size);
        context.FillRectangle(_ground, bounds);
        if (Space is not { } space || space.Axes.Count == 0)
        {
            return;
        }

        if (space.Problem.Length > 0)
        {
            DrawText(context, space.Problem, new Point(Left, Top), _faint, 12);
        }

        (Vector2 low, Vector2 high) = FindRange(space);
        DrawAxes(context, space, low, high);
        if (ShowGrid)
        {
            DrawWeightGrid(context, space, low, high);
        }

        if (space.Examples.Count == 0)
        {
            return;
        }

        if (ShowFaces)
        {
            DrawFaces(context, space, low, high);
        }

        DrawExtrapolated(context, space, low, high);
        DrawExamples(context, space, low, high);
        DrawCursor(context, space, low, high);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Space is not { } space || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        (Vector2 low, Vector2 high) = FindRange(space);
        Point at = e.GetPosition(this);
        int picked = Pick(space, at, low, high);
        if (e.ClickCount == 2)
        {
            _dragged = -1;
            _movingCursor = false;
            e.Handled = true;
            if (picked >= 0)
            {
                _ = AskRemove(space, space.Examples[picked]);
                return;
            }

            Vector2 place = ToValue(at, low, high);
            OfferClips(place);
            return;
        }

        if (picked >= 0)
        {
            space.Selected = space.Examples[picked];
            _dragged = space.Examples[picked].IsCopy ? -1 : picked;
            _dragPlace = space.Examples[picked].Position;
        }
        else
        {
            _movingCursor = true;
            space.Cursor = ToValue(at, low, high);
        }

        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (Space is not { } space || (_dragged < 0 && !_movingCursor))
        {
            return;
        }

        (Vector2 low, Vector2 high) = FindRange(space);
        Point pointer = e.GetPosition(this);
        Vector2 value = ToValue(pointer, low, high);
        if (_movingCursor)
        {
            space.Cursor = value;
            return;
        }

        _dragPlace = value;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (Space is { } space && _dragged >= 0 && _dragPlace != space.Examples[_dragged].Position)
        {
            Vector2 place = Round(_dragPlace);
            space.MoveExample(_dragged, place);
        }

        _dragged = -1;
        _movingCursor = false;
        e.Pointer.Capture(null);
    }

    private void HandleSpaceChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();

    /// <summary>Opens the character's clips at the pointer; the one clicked is added as an example at the place.</summary>
    private void OfferClips(Vector2 place)
    {
        if (Picker is not { } picker)
        {
            return;
        }

        _addAt = Round(place);
        if (_addFlyout is null)
        {
            ClipPickerView view = new();
            view.Tapped += HandleClipTapped;
            _addFlyout = new Flyout { Content = view, Placement = PlacementMode.Pointer };
        }

        if (_addFlyout.Content is ClipPickerView shown)
        {
            shown.DataContext = picker;
        }

        _addFlyout.ShowAt(this, showAtPointer: true);
    }

    private void HandleClipTapped(object? sender, TappedEventArgs e)
    {
        if (Space is not { } space || sender is not ClipPickerView { Picked: string path })
        {
            return;
        }

        // An example plays a clip; a blend space is not one.
        if (!path.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        space.AddExample(path, _addAt);
        _addFlyout?.Hide();
    }

    /// <summary>Asks before taking the example out of the blend space; a copy at the back is the example it copies.</summary>
    private async Task AskRemove(BlendSpaceToolViewModel space, BlendSpaceExampleRow example)
    {
        if (TopLevel.GetTopLevel(this) is not Window window)
        {
            return;
        }

        bool remove = await ConfirmPrompt.Ask(window, "Remove example?", example.Name, "Remove");
        if (remove && example.Index < space.Examples.Count(static row => !row.IsCopy))
        {
            space.RemoveExample(example.Index);
        }
    }

    private void HandleDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DroppedClip(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    /// <summary>Adds the clip dropped from the drawer as an example where it lands.</summary>
    private void HandleDrop(object? sender, DragEventArgs e)
    {
        if (Space is not { } space || DroppedClip(e) is not { } clip)
        {
            return;
        }

        (Vector2 low, Vector2 high) = FindRange(space);
        Point at = e.GetPosition(this);
        Vector2 place = ToValue(at, low, high);
        Vector2 rounded = Round(place);
        space.AddExample(clip, rounded);
        e.Handled = true;
    }

    private void Paint()
    {
        if (_painted)
        {
            return;
        }

        Color ink = ThemeColors.Find(this, "EditorMutedTextBrush");
        Color accent = ThemeColors.Find(this, "EditorAccentBrush");
        _ink = new SolidColorBrush(ink);
        _faint = ThemeColors.Brush(this, "EditorHintBrush");
        _accent = new SolidColorBrush(accent);
        _accentFill = ThemeColors.Brush(this, "EditorFillBrush");
        _ground = ThemeColors.Brush(this, "EditorFrameBrush");
        _tagBack = ThemeColors.Brush(this, "EditorOverlayBrush");
        _gridPen = MakeInkPen(ink, 0.19);
        _axisPen = MakeInkPen(ink, 0.44);
        _facePen = MakeInkPen(ink, 0.5);
        _weightGridPen = MakeInkPen(ink, 0.09);
        _accentPen = new Pen(_accent, 1.5);
        _examplePen = new Pen(_ink, 1.5);
        _copyPen = new Pen(_faint, 1, CopyDashes);
        _painted = true;
    }

    private static Pen MakeInkPen(Color ink, double share)
    {
        Color faded = ThemeColors.Fade(ink, share);
        SolidColorBrush brush = new(faded);
        return new Pen(brush, 1);
    }

    private static string? DroppedClip(DragEventArgs e)
    {
        AssetEntry? asset = AssetDrag.GetEntry(e.DataTransfer);
        if (asset is null || !asset.Path.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return asset.Path;
    }

    /// <summary>The values the plot spans: the axes' reach with a little room, and nice ends.</summary>
    private static (Vector2 Low, Vector2 High) FindRange(BlendSpaceToolViewModel space)
    {
        // A blend space whose file names no axis yet spans 0 to 1 both ways.
        Vector2 low = Vector2.Zero;
        Vector2 high = Vector2.One;
        if (space.Axes.Count > 0)
        {
            low.X = space.Axes[0].Minimum;
            high.X = space.Axes[0].Maximum;
        }

        if (space.Axes.Count > 1)
        {
            low.Y = space.Axes[1].Minimum;
            high.Y = space.Axes[1].Maximum;
        }

        Vector2 least = new(0.5f);
        Vector2 room = Vector2.Max((high - low) * 0.05f, least);
        return (low - room, high + room);
    }

    private Point ToPoint(Vector2 value, Vector2 low, Vector2 high)
    {
        double width = Math.Max(Bounds.Width - Left - Right, 1);
        double height = Math.Max(Bounds.Height - Top - Bottom, 1);
        double x = Left + ((value.X - low.X) / (high.X - low.X) * width);
        double y = Top + height - ((value.Y - low.Y) / (high.Y - low.Y) * height);
        return new Point(x, y);
    }

    private Vector2 ToValue(Point point, Vector2 low, Vector2 high)
    {
        double width = Math.Max(Bounds.Width - Left - Right, 1);
        double height = Math.Max(Bounds.Height - Top - Bottom, 1);
        float x = (float)(low.X + ((point.X - Left) / width * (high.X - low.X)));
        float y = (float)(low.Y + ((Top + height - point.Y) / height * (high.Y - low.Y)));
        if (Space is { Axes.Count: < 2 })
        {
            y = 0;
        }

        return new Vector2(x, y);
    }

    private int Pick(BlendSpaceToolViewModel space, Point at, Vector2 low, Vector2 high)
    {
        for (int example = 0; example < space.Examples.Count; example++)
        {
            Point point = ToPoint(space.Examples[example].Position, low, high);
            Avalonia.Vector distance = at - point;
            if (Math.Sqrt((distance.X * distance.X) + (distance.Y * distance.Y)) <= PickRadius)
            {
                return example;
            }
        }

        return -1;
    }

    private void DrawAxes(DrawingContext context, BlendSpaceToolViewModel space, Vector2 low, Vector2 high)
    {
        double bottom = Bounds.Height - Bottom;
        foreach (float tick in Ticks(low.X, high.X))
        {
            Point foot = ToPoint(new Vector2(tick, low.Y), low, high);
            context.DrawLine(_gridPen, new Point(foot.X, Top), new Point(foot.X, bottom));
            string label = (tick + 0f).ToString("0.##", CultureInfo.InvariantCulture);
            FormattedText text = MakeText(label, _faint, 11);
            context.DrawText(text, new Point(foot.X - (text.Width / 2), bottom + 6));
        }

        if (space.Axes.Count > 1)
        {
            foreach (float tick in Ticks(low.Y, high.Y))
            {
                Point side = ToPoint(new Vector2(low.X, tick), low, high);
                context.DrawLine(_gridPen, new Point(Left, side.Y), new Point(Bounds.Width - Right, side.Y));
                string label = (tick + 0f).ToString("0.##", CultureInfo.InvariantCulture);
                FormattedText text = MakeText(label, _faint, 11);
                context.DrawText(text, new Point(Left - text.Width - 8, side.Y - (text.Height / 2)));
            }

            BlendSpaceAxisRow y = space.Axes[1];
            DrawText(context, $"{y.Name} {y.Unit}".Trim(), new Point(Left - 40, Top - 30), _faint, 11);
        }

        context.DrawLine(_axisPen, new Point(Left, bottom), new Point(Bounds.Width - Right, bottom));
        BlendSpaceAxisRow x = space.Axes[0];
        FormattedText title = MakeText($"{x.Name} {x.Unit}".Trim(), _faint, 11);
        double middle = Left + ((Bounds.Width - Left - Right - title.Width) / 2);
        context.DrawText(title, new Point(middle, bottom + 26));
    }

    /// <summary>The lines of the grid the weights are worked out on, faint.</summary>
    private void DrawWeightGrid(DrawingContext context, BlendSpaceToolViewModel space, Vector2 low, Vector2 high)
    {
        if (space.Built is not { } built)
        {
            return;
        }

        double bottom = Bounds.Height - Bottom;
        foreach (float line in built.GetGridLines(0))
        {
            Point foot = ToPoint(new Vector2(line, low.Y), low, high);
            context.DrawLine(_weightGridPen, new Point(foot.X, Top), new Point(foot.X, bottom));
        }

        if (built.Axes.Count < 2)
        {
            return;
        }

        foreach (float line in built.GetGridLines(1))
        {
            Point side = ToPoint(new Vector2(low.X, line), low, high);
            context.DrawLine(_weightGridPen, new Point(Left, side.Y), new Point(Bounds.Width - Right, side.Y));
        }
    }

    /// <summary>The fastest example again at the top of the speed range, hollow and dashed, joined to it.</summary>
    private void DrawExtrapolated(DrawingContext context, BlendSpaceToolViewModel space, Vector2 low, Vector2 high)
    {
        if (space.Extrapolated is not { } extrapolated)
        {
            return;
        }

        Point point = ToPoint(extrapolated.Position, low, high);
        BlendSpaceExampleRow? fastest = space.Examples.FirstOrDefault(row => !row.IsCopy && row.Clip == extrapolated.Clip);
        if (fastest is not null)
        {
            Point from = ToPoint(fastest.Position, low, high);
            context.DrawLine(_copyPen, from, point);
        }

        context.DrawEllipse(_ground, _copyPen, point, ExampleRadius, ExampleRadius);
        FormattedText text = MakeText($"{extrapolated.Name}, extrapolated", _faint, 12);
        context.DrawText(text, new Point(point.X + ExampleRadius + 6, point.Y - (text.Height / 2)));
    }

    private void DrawFaces(DrawingContext context, BlendSpaceToolViewModel space, Vector2 low, Vector2 high)
    {
        int size = space.Axes.Count + 1;
        IReadOnlyList<int> faces = space.Faces;
        float[] weights = space.Weights;
        for (int start = 0; start + size <= faces.Count; start += size)
        {
            StreamGeometry geometry = new();
            using (StreamGeometryContext outline = geometry.Open())
            {
                for (int corner = 0; corner < size; corner++)
                {
                    int example = faces[start + corner];
                    Vector2 place = PlaceOf(space, example);
                    Point point = ToPoint(place, low, high);
                    if (corner == 0)
                    {
                        outline.BeginFigure(point, isFilled: true);
                    }
                    else
                    {
                        outline.LineTo(point);
                    }
                }

                outline.EndFigure(isClosed: size > 2);
            }

            float shared = 0;
            for (int corner = 0; corner < size; corner++)
            {
                int example = faces[start + corner];
                shared += example < weights.Length ? weights[example] : 0;
            }

            bool holdsCursor = shared > 0.999f;
            context.DrawGeometry(holdsCursor ? _accentFill : null, holdsCursor ? _accentPen : _facePen, geometry);
        }
    }

    private void DrawExamples(DrawingContext context, BlendSpaceToolViewModel space, Vector2 low, Vector2 high)
    {
        float[] weights = space.Weights;
        for (int example = 0; example < space.Examples.Count; example++)
        {
            BlendSpaceExampleRow row = space.Examples[example];
            Vector2 place = PlaceOf(space, example);
            Point point = ToPoint(place, low, high);
            float weight = example < weights.Length ? weights[example] : 0;
            bool weighs = weight > 0.005f;
            bool chosen = ReferenceEquals(row, space.Selected);
            double radius = chosen ? ExampleRadius + 3 : ExampleRadius;
            Pen pen = row.IsCopy ? _copyPen : _examplePen;
            context.DrawEllipse(weighs ? _accent : _ground, weighs ? _accentPen : pen, point, radius, radius);
            if (chosen)
            {
                context.DrawEllipse(null, _accentPen, point, radius + 4, radius + 4);
            }

            string name = row.IsCopy ? $"{row.Name}, wrapped" : row.Name;
            FormattedText text = MakeText(name, row.IsCopy ? _faint : _ink, 12);
            Point at = new(point.X - text.Width - radius - 4, point.Y - text.Height);
            context.DrawText(text, at);
            if (weighs && ShowWeights)
            {
                string shown = weight.ToString("0.00", CultureInfo.InvariantCulture);
                FormattedText share = MakeText(shown, _accent, 12);
                context.DrawText(share, new Point(at.X, point.Y));
            }
        }
    }

    private void DrawCursor(DrawingContext context, BlendSpaceToolViewModel space, Vector2 low, Vector2 high)
    {
        Point point = ToPoint(space.Cursor, low, high);
        context.DrawEllipse(null, _accentPen, point, 9, 9);
        context.DrawLine(_accentPen, new Point(point.X - 13, point.Y), new Point(point.X + 13, point.Y));
        context.DrawLine(_accentPen, new Point(point.X, point.Y - 13), new Point(point.X, point.Y + 13));
        FormattedText text = MakeText(space.CursorText, _accent, 12);
        Rect tag = new(point.X + 18, point.Y - 22, text.Width + 12, text.Height + 6);
        context.DrawRectangle(_tagBack, _accentPen, tag, 3, 3);
        context.DrawText(text, new Point(tag.X + 6, tag.Y + 3));
    }

    /// <summary>An example's place, or where it is being dragged to.</summary>
    private Vector2 PlaceOf(BlendSpaceToolViewModel space, int example)
    {
        if (example == _dragged)
        {
            return _dragPlace;
        }

        return example < space.Examples.Count ? space.Examples[example].Position : Vector2.Zero;
    }

    /// <summary>Round values a little, so a drag writes 1.3 rather than 1.29871.</summary>
    private static Vector2 Round(Vector2 value)
    {
        float x = MathF.Round(value.X, 2);
        float y = MathF.Round(value.Y, 2);
        return new Vector2(x, y);
    }

    /// <summary>Ticks at a round step, four to eight of them across the range.</summary>
    private static List<float> Ticks(float low, float high)
    {
        double span = Math.Max(high - low, 1e-3);
        double rough = span / 5;
        double exponent = Math.Log10(rough);
        double digits = Math.Floor(exponent);
        double power = Math.Pow(10, digits);
        double[] steps = [1, 2, 2.5, 5, 10];
        double step = power;
        foreach (double factor in steps)
        {
            if (factor * power >= rough)
            {
                step = factor * power;
                break;
            }
        }

        List<float> ticks = [];
        double first = Math.Ceiling(low / step) * step;
        for (double tick = first; tick <= high + 1e-6; tick += step)
        {
            ticks.Add((float)tick);
        }

        return ticks;
    }

    private static void DrawText(DrawingContext context, string text, Point at, IBrush brush, double size)
    {
        FormattedText formatted = MakeText(text, brush, size);
        context.DrawText(formatted, at);
    }

    private static FormattedText MakeText(string text, IBrush brush, double size)
    {
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, size, brush);
    }
}
