using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Assets.References;
using FlickerVoid.EditorLegacy.Controls;

namespace FlickerVoid.EditorLegacy.References;

/// <summary>
/// Draws the references' wires as the flow graph draws its own: curves left to right, solid for a file named by its path or kept
/// beside a model, dashed in the reference blue for a data asset named by its id (rule R15), dotted for code; the selected card's
/// wires in the accent. A second layer over the cards draws the rings at the wires' ends and the labels at their middles, saying
/// where the file is named.
/// </summary>
public sealed class ReferenceWires : Control
{
    public static readonly StyledProperty<ReferenceGraphViewModel?> GraphProperty =
        AvaloniaProperty.Register<ReferenceWires, ReferenceGraphViewModel?>(nameof(Graph));

    /// <summary>Whether this layer draws the rings and labels over the cards, rather than the wires under them.</summary>
    public static readonly StyledProperty<bool> DrawsMarksProperty = AvaloniaProperty.Register<ReferenceWires, bool>(nameof(DrawsMarks));

    private const double WireWidth = 1.6;
    private const double ActiveWidth = 2;
    private const double RingRadius = 4.5;
    private const double LabelHeight = 18;
    private const double LabelPadding = 7;
    private const double LabelSize = 11;

    private ReferenceGraphViewModel? _watched;
    private Looks? _looks;

    static ReferenceWires()
    {
        AffectsRender<ReferenceWires>(GraphProperty);
    }

    public ReferenceGraphViewModel? Graph
    {
        get => GetValue(GraphProperty);
        set => SetValue(GraphProperty, value);
    }

    public bool DrawsMarks
    {
        get => GetValue(DrawsMarksProperty);
        set => SetValue(DrawsMarksProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Graph is not { } graph)
        {
            return;
        }

        Looks looks = _looks ??= new Looks(this);
        ReferenceNodeViewModel? selected = graph.Selected;
        List<ReferenceLinkViewModel> links = [.. graph.Links];
        // The selected card's wires last, so they lie over the rest.
        links.Sort((first, second) => IsActive(first, selected).CompareTo(IsActive(second, selected)));
        if (DrawsMarks)
        {
            DrawMarks(context, looks, links);
            return;
        }

        foreach (ReferenceLinkViewModel link in links)
        {
            Pen pen = looks.Choose(link.Kind, IsActive(link, selected));
            Point start = new(link.StartX, link.StartY);
            Point end = new(link.EndX, link.EndY);
            DrawWire(context, pen, start, end);
        }
    }

    private void DrawMarks(DrawingContext context, Looks looks, List<ReferenceLinkViewModel> links)
    {
        foreach (ReferenceLinkViewModel link in links)
        {
            DrawRing(context, looks, new Point(link.StartX, link.StartY));
            DrawRing(context, looks, new Point(link.EndX, link.EndY));
        }

        foreach (ReferenceLinkViewModel link in links.Where(static link => link.HasLabel))
        {
            DrawLabel(context, looks, link);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GraphProperty)
        {
            Watch(Graph);
        }
    }

    private static bool IsActive(ReferenceLinkViewModel link, ReferenceNodeViewModel? selected) => selected is not null && link.Touches(selected);

    /// <summary>A curve leaving and reaching its ends level, as the flow graph's wires do.</summary>
    private static void DrawWire(DrawingContext context, Pen pen, Point start, Point end)
    {
        double bend = Math.Max(50, Math.Abs(end.X - start.X) / 2);
        StreamGeometry geometry = new();
        using (StreamGeometryContext figure = geometry.Open())
        {
            figure.BeginFigure(start, false);
            Point first = new(start.X + bend, start.Y);
            Point second = new(end.X - bend, end.Y);
            figure.CubicBezierTo(first, second, end);
            figure.EndFigure(false);
        }

        context.DrawGeometry(null, pen, geometry);
    }

    private static void DrawRing(DrawingContext context, Looks looks, Point at)
    {
        context.DrawEllipse(looks.RingFill, looks.Ring, at, RingRadius, RingRadius);
    }

    /// <summary>A pill at the wire's middle with where the file is named; blue for an id, with its mark.</summary>
    private void DrawLabel(DrawingContext context, Looks looks, ReferenceLinkViewModel link)
    {
        bool byId = link.Kind == ContentLinkKind.Id;
        string text = byId ? $"# {link.Label}" : link.Label;
        IBrush ink = byId ? looks.Blue : looks.LabelText;
        FontFamily family = TextElement.GetFontFamily(this);
        Typeface typeface = new(family);
        FormattedText formatted = new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, LabelSize, ink);
        double width = formatted.Width + (2 * LabelPadding);
        Rect box = new(link.LabelX - (width / 2), link.LabelY - (LabelHeight / 2), width, LabelHeight);
        Pen edge = byId ? looks.IdEdge : looks.LabelEdge;
        context.DrawRectangle(looks.LabelFill, edge, box, LabelHeight / 2, LabelHeight / 2);
        Point origin = new(box.X + LabelPadding, box.Y + ((LabelHeight - formatted.Height) / 2));
        context.DrawText(formatted, origin);
    }

    private void Watch(ReferenceGraphViewModel? graph)
    {
        if (_watched is not null)
        {
            _watched.Links.CollectionChanged -= HandleLinksChanged;
            _watched.PropertyChanged -= HandleGraphChanged;
        }

        _watched = graph;
        if (graph is not null)
        {
            graph.Links.CollectionChanged += HandleLinksChanged;
            graph.PropertyChanged += HandleGraphChanged;
        }
    }

    private void HandleLinksChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private void HandleGraphChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReferenceGraphViewModel.Selected))
        {
            InvalidateVisual();
        }
    }

    /// <summary>The pens and brushes the wires draw with, from the theme.</summary>
    private sealed class Looks
    {
        public Looks(StyledElement element)
        {
            IBrush wire = ThemeColors.Brush(element, "EditorHintBrush");
            IBrush accent = ThemeColors.Brush(element, "EditorAccentBrush");
            Blue = ThemeColors.Brush(element, "EditorSaveBrush");
            LabelText = ThemeColors.Brush(element, "EditorMutedTextBrush");
            LabelFill = ThemeColors.Brush(element, "EditorPanelBrush");
            RingFill = ThemeColors.Brush(element, "EditorFrameBrush");
            IBrush line = ThemeColors.Brush(element, "EditorLineBrush");
            Color blue = ThemeColors.Find(element, "EditorSaveBrush");
            Color panel = ThemeColors.Find(element, "EditorPanelBrush");
            Color idEdge = ThemeColors.Mix(blue, panel, 0.55);
            DashStyle dashes = new([4, 3], 0);
            DashStyle dots = new([1, 2.5], 0);
            Path = new Pen(wire, WireWidth);
            Id = new Pen(Blue, WireWidth) { DashStyle = dashes };
            Code = new Pen(wire, WireWidth) { DashStyle = dots, LineCap = PenLineCap.Round };
            ActivePath = new Pen(accent, ActiveWidth);
            ActiveId = new Pen(accent, ActiveWidth) { DashStyle = dashes };
            ActiveCode = new Pen(accent, ActiveWidth) { DashStyle = dots, LineCap = PenLineCap.Round };
            Ring = new Pen(ThemeColors.Brush(element, "EditorMutedTextBrush"), 1.5);
            LabelEdge = new Pen(line, 1);
            IdEdge = new Pen(new SolidColorBrush(idEdge), 1);
        }

        public IBrush Blue { get; }

        public IBrush LabelText { get; }

        public IBrush LabelFill { get; }

        public IBrush RingFill { get; }

        public Pen Path { get; }

        public Pen Id { get; }

        public Pen Code { get; }

        public Pen ActivePath { get; }

        public Pen ActiveId { get; }

        public Pen ActiveCode { get; }

        public Pen Ring { get; }

        public Pen LabelEdge { get; }

        public Pen IdEdge { get; }

        public Pen Choose(ContentLinkKind kind, bool active)
        {
            return kind switch
            {
                ContentLinkKind.Id => active ? ActiveId : Id,
                ContentLinkKind.Code => active ? ActiveCode : Code,
                _ => active ? ActivePath : Path,
            };
        }
    }
}
