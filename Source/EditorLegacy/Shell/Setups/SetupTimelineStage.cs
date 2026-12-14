using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Controls.Timelines;
using FlickerVoid.EditorLegacy.Core.Setups.Live;
using FlickerVoid.EditorLegacy.Core.Setups.Timelines;

using AvaloniaPoint = Avalonia.Point;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>
/// The Timelines view's stage (board 12): what a timeline does at the time shown, seen in perspective from beside the actor and
/// what it acts on. A grid on the ground fading out; each bound character as a body with its bones and joints over it, sized by its
/// height, the actor's last poses faint behind it; the other bound entities as dashed boxes; a chip naming each binding (with its
/// icon) and its entity; the places the clips go to, ringed, the chosen in the accent; where the stance stands the player, a ring on
/// the ground with a tick the way it faces; the reach as a crosshair, filled for a moment as the Use event passes; the ground a door's
/// leaf sweeps as a thin arc; a reach falling short as a dashed line with its metres; dashed lines from a warped joint to its place;
/// and the axes at the top right. A drag turns the view about what it frames, the wheel brings it nearer, a double click frames it
/// again, as does a shot of other stand-ins.
/// </summary>
public sealed class SetupTimelineStage : Control
{
    public static readonly StyledProperty<TimelineShot?> ShotProperty = AvaloniaProperty.Register<SetupTimelineStage, TimelineShot?>(nameof(Shot));

    public static readonly StyledProperty<bool> ShowsBonesProperty = AvaloniaProperty.Register<SetupTimelineStage, bool>(nameof(ShowsBones), true);

    public static readonly StyledProperty<bool> ShowsPlacesProperty = AvaloniaProperty.Register<SetupTimelineStage, bool>(nameof(ShowsPlaces), true);

    /// <summary>Whether a click picks the actor's joint under it, told by <see cref="JointPicked"/>, rather than turning the view.</summary>
    public static readonly StyledProperty<bool> PicksJointProperty = AvaloniaProperty.Register<SetupTimelineStage, bool>(nameof(PicksJoint));

    private const float FieldOfView = 0.52f;
    private const float DefaultPitch = 0.16f;
    private const float BodyWidth = 0.13f;
    private const float HeadRadius = 0.12f;
    private const float PersonHeight = 1.75f;
    private const float StandRadius = 0.22f;
    private const int ArcSteps = 24;
    private const float GridStep = 0.5f;
    private const double ChipHeight = 22;
    private const double AxisLength = 34;
    private const double PickReach = 14;

    private float _yaw = float.NaN;
    private float _pitch = DefaultPitch;
    private float _zoom = 1;
    private Vector3 _framedFocus;
    private float _framedRadius;
    private Vector3 _center;
    private float _ground;
    private float _distance = 3;
    private float _autoYaw;
    private AvaloniaPoint? _dragFrom;
    private Matrix4x4 _view;
    private double _focal;
    private AvaloniaPoint _middle;

    static SetupTimelineStage()
    {
        AffectsRender<SetupTimelineStage>(ShotProperty, ShowsBonesProperty, ShowsPlacesProperty);
    }

    public SetupTimelineStage()
    {
        ClipToBounds = true;
    }

    public TimelineShot? Shot
    {
        get => GetValue(ShotProperty);
        set => SetValue(ShotProperty, value);
    }

    public bool ShowsBones
    {
        get => GetValue(ShowsBonesProperty);
        set => SetValue(ShowsBonesProperty, value);
    }

    public bool ShowsPlaces
    {
        get => GetValue(ShowsPlacesProperty);
        set => SetValue(ShowsPlacesProperty, value);
    }

    public bool PicksJoint
    {
        get => GetValue(PicksJointProperty);
        set => SetValue(PicksJointProperty, value);
    }

    /// <summary>Whether a drag or the wheel moved the view from the one it frames by itself.</summary>
    public bool IsTurned => !float.IsNaN(_yaw) || _pitch != DefaultPitch || _zoom != 1;

    /// <summary>Told the name of the actor's joint clicked while <see cref="PicksJoint"/>.</summary>
    public event Action<string>? JointPicked;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PicksJointProperty)
        {
            Cursor = PicksJoint ? new Cursor(StandardCursorType.Cross) : Cursor.Default;
        }
    }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);
        context.FillRectangle(ThemeColors.Brush(this, "EditorPreviewBrush"), bounds);
        if (Shot is not { } shot)
        {
            return;
        }

        Frame(shot);
        PlaceCamera(bounds);
        DrawGround(context);
        foreach (ShotBox box in shot.Boxes)
        {
            DrawBox(context, box);
        }

        foreach (ShotFigure figure in shot.Figures.Where(static figure => figure.IsGhost))
        {
            DrawFigure(context, figure);
        }

        foreach (ShotFigure figure in shot.Figures.Where(static figure => !figure.IsGhost))
        {
            DrawFigure(context, figure);
        }

        if (ShowsPlaces)
        {
            if (shot.Sweep is { } sweep)
            {
                DrawSweep(context, sweep);
            }

            foreach (ShotLine line in shot.Lines)
            {
                DrawLine(context, line);
            }

            foreach (ShotMark mark in shot.Marks)
            {
                DrawMark(context, mark, shot.Used);
            }

            DrawShort(context, shot);
        }

        foreach (ShotFigure figure in shot.Figures.Where(static figure => !figure.IsGhost && figure.Binding.Length > 0))
        {
            DrawFigureChip(context, figure);
        }

        foreach (ShotBox box in shot.Boxes)
        {
            DrawBoxChip(context, box);
        }

        DrawAxes(context, bounds);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.ClickCount == 2)
        {
            _yaw = float.NaN;
            _pitch = DefaultPitch;
            _zoom = 1;
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (PicksJoint && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && FindJoint(e.GetPosition(this)) is { } joint)
        {
            JointPicked?.Invoke(joint);
            e.Handled = true;
            return;
        }

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _dragFrom = e.GetPosition(this);
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragFrom is not { } from)
        {
            return;
        }

        AvaloniaPoint at = e.GetPosition(this);
        float yaw = float.IsNaN(_yaw) ? _autoYaw : _yaw;
        _yaw = yaw - (float)((at.X - from.X) * 0.008);
        _pitch = Math.Clamp(_pitch + (float)((at.Y - from.Y) * 0.006), 0.02f, 1.35f);
        _dragFrom = at;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragFrom = null;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        float step = MathF.Pow(0.9f, (float)e.Delta.Y);
        _zoom = Math.Clamp(_zoom * step, 0.25f, 4);
        InvalidateVisual();
        e.Handled = true;
    }

    /// <summary>
    /// Frames the shot once for each place it is played from: the middle between the actor and the first box, the ground under the
    /// lowest joint, far enough back to hold them all, seen from beside the line from the actor to what it acts on; a view turned
    /// before goes back to this one (#25).
    /// </summary>
    private void Frame(TimelineShot shot)
    {
        if (shot.Focus == _framedFocus && shot.Radius == _framedRadius)
        {
            return;
        }

        _framedFocus = shot.Focus;
        _framedRadius = shot.Radius;
        _yaw = float.NaN;
        _pitch = DefaultPitch;
        _zoom = 1;
        Vector3 low = new(float.MaxValue);
        Vector3 high = new(float.MinValue);
        foreach (ShotFigure figure in shot.Figures)
        {
            foreach (Vector3 joint in figure.Pose.Joints)
            {
                low = Vector3.Min(low, joint);
                high = Vector3.Max(high, joint);
            }
        }

        foreach (ShotBox box in shot.Boxes)
        {
            foreach (Vector3 corner in box.Corners)
            {
                low = Vector3.Min(low, corner);
                high = Vector3.Max(high, corner);
            }
        }

        if (low.X > high.X)
        {
            low = shot.Focus - new Vector3(shot.Radius);
            high = shot.Focus + new Vector3(shot.Radius);
        }

        ShotFigure? first = shot.Figures.FirstOrDefault(static figure => !figure.IsGhost);
        Vector3 actor = first?.Pose.Joints[0] ?? shot.Focus;
        _ground = low.Y;
        _center = (low + high) / 2;
        float height = high.Y - low.Y;
        Vector2 across = new(high.X - low.X, high.Z - low.Z);
        float span = MathF.Max(across.Length(), 0.5f);
        float tangent = MathF.Tan(FieldOfView / 2);
        float upright = height * 0.75f / tangent;
        float wide = span * 0.55f / tangent / 1.6f;
        _distance = MathF.Max(MathF.Max(upright, wide), 1.5f);
        Vector3 toward = _center - actor;
        if (first is not null && (first.Forward.X * first.Forward.X) + (first.Forward.Z * first.Forward.Z) > 1e-4f)
        {
            toward = first.Forward;
        }
        else if (shot.Boxes.Count > 0)
        {
            Vector3 box = Centre(shot.Boxes[0]);
            toward = box - actor;
        }

        _autoYaw = toward.X * toward.X + toward.Z * toward.Z > 1e-4f ? MathF.Atan2(-toward.Z, toward.X) : 0.6f;
    }

    private void PlaceCamera(Rect bounds)
    {
        float yaw = float.IsNaN(_yaw) ? _autoYaw : _yaw;
        float distance = _distance * _zoom;
        Vector3 back = new(MathF.Sin(yaw) * MathF.Cos(_pitch), MathF.Sin(_pitch), MathF.Cos(yaw) * MathF.Cos(_pitch));
        Vector3 eye = _center + (back * distance);
        _view = Matrix4x4.CreateLookAt(eye, _center, Vector3.UnitY);
        _focal = bounds.Height / 2 / Math.Tan(FieldOfView / 2);
        _middle = new AvaloniaPoint(bounds.Width / 2, bounds.Height / 2);
    }

    /// <summary>A point of the world on the stage and how many pixels a metre takes there; null behind the eye.</summary>
    private (AvaloniaPoint Point, double PixelsPerMetre)? Project(Vector3 world)
    {
        Vector3 seen = Vector3.Transform(world, _view);
        float depth = -seen.Z;
        if (depth < 0.05f)
        {
            return null;
        }

        double scale = _focal / depth;
        AvaloniaPoint point = new(_middle.X + (seen.X * scale), _middle.Y - (seen.Y * scale));
        return (point, scale);
    }

    private void DrawGround(DrawingContext context)
    {
        Color line = ThemeColors.Find(this, "EditorLineBrush");
        float reach = MathF.Max(_distance * 1.2f, 3);
        int count = (int)MathF.Ceiling(reach / GridStep);
        float baseX = MathF.Round(_center.X / GridStep) * GridStep;
        float baseZ = MathF.Round(_center.Z / GridStep) * GridStep;
        for (int index = -count; index <= count; index++)
        {
            float x = baseX + (index * GridStep);
            float z = baseZ + (index * GridStep);
            for (int piece = -count; piece < count; piece++)
            {
                float from = piece * GridStep;
                float to = from + GridStep;
                DrawGroundPiece(context, line, new Vector3(x, _ground, baseZ + from), new Vector3(x, _ground, baseZ + to), reach);
                DrawGroundPiece(context, line, new Vector3(baseX + from, _ground, z), new Vector3(baseX + to, _ground, z), reach);
            }
        }
    }

    private void DrawGroundPiece(DrawingContext context, Color line, Vector3 from, Vector3 to, float reach)
    {
        Vector3 middle = (from + to) / 2;
        float apart = Vector2.Distance(new Vector2(middle.X, middle.Z), new Vector2(_center.X, _center.Z));
        double share = 0.7 * (1 - Math.Clamp(apart / reach, 0, 1));
        if (share <= 0.02 || Project(from) is not { } start || Project(to) is not { } end)
        {
            return;
        }

        IPen pen = TimelineDrawing.Pen(ThemeColors.Fade(line, share), 1);
        context.DrawLine(pen, start.Point, end.Point);
    }

    private void DrawBox(DrawingContext context, ShotBox box)
    {
        Color muted = ThemeColors.Find(this, "EditorMutedTextBrush");
        IPen pen = TimelineDrawing.Pen(ThemeColors.Fade(muted, 0.6), 1, dashed: true);
        for (int corner = 0; corner < 8; corner++)
        {
            for (int axis = 1; axis < 8; axis <<= 1)
            {
                int other = corner | axis;
                if (other == corner || Project(box.Corners[corner]) is not { } from || Project(box.Corners[other]) is not { } to)
                {
                    continue;
                }

                context.DrawLine(pen, from.Point, to.Point);
            }
        }
    }

    /// <summary>A character's body as thick strokes along its bones and a round head, then its bones and joints over it.</summary>
    private void DrawFigure(DrawingContext context, ShotFigure figure)
    {
        LivePose pose = figure.Pose;
        Color body = ThemeColors.Find(this, "EditorFigureBrush");
        Color ink = ThemeColors.Find(this, "EditorTextBrush");
        float size = SizeOf(figure);
        using DrawingContext.PushedState faded = context.PushOpacity(figure.IsGhost ? 0.22 : 1);
        float ground = pose.Joints.Min(static joint => joint.Y);
        for (int joint = 0; joint < pose.Joints.Length; joint++)
        {
            if (!IsDrawn(pose, joint, ground) || Project(pose.Joints[pose.Parents[joint]]) is not { } from || Project(pose.Joints[joint]) is not { } to)
            {
                continue;
            }

            double width = BodyWidth * size * (from.PixelsPerMetre + to.PixelsPerMetre) / 2;
            Pen limb = new(TimelineDrawing.Brush(body), width, lineCap: PenLineCap.Round);
            context.DrawLine(limb, from.Point, to.Point);
        }

        int head = FindHead(pose);
        if (head >= 0 && Project(pose.Joints[head]) is { } top)
        {
            double radius = HeadRadius * size * top.PixelsPerMetre;
            context.DrawEllipse(TimelineDrawing.Brush(body), null, top.Point, radius, radius);
        }

        if (!ShowsBones || figure.IsGhost)
        {
            return;
        }

        IPen bone = TimelineDrawing.Pen(ThemeColors.Fade(ink, 0.85), 1.2);
        for (int joint = 0; joint < pose.Joints.Length; joint++)
        {
            if (!IsDrawn(pose, joint, ground) || Project(pose.Joints[pose.Parents[joint]]) is not { } from || Project(pose.Joints[joint]) is not { } to)
            {
                continue;
            }

            context.DrawLine(bone, from.Point, to.Point);
            context.DrawEllipse(null, bone, to.Point, 2.6, 2.6);
        }
    }

    /// <summary>How big a figure's body and head are drawn beside a person's, by its height (#23).</summary>
    private static float SizeOf(ShotFigure figure) => figure.Height > 0.05f ? figure.Height / PersonHeight : 1;

    /// <summary>Whether the bone to a joint is drawn: it has a parent, which is not a root lying on the ground (as the UE5 Mannequin's).</summary>
    private static bool IsDrawn(LivePose pose, int joint, float ground)
    {
        int parent = pose.Parents[joint];
        if (parent < 0)
        {
            return false;
        }

        bool parentIsRoot = pose.Parents[parent] < 0;
        return !parentIsRoot || pose.Joints[parent].Y - ground > 0.1f;
    }

    /// <summary>The highest joint ending a chain, where the head is drawn.</summary>
    private static int FindHead(LivePose pose)
    {
        bool[] hasChild = new bool[pose.Joints.Length];
        foreach (int parent in pose.Parents)
        {
            if (parent >= 0)
            {
                hasChild[parent] = true;
            }
        }

        int head = -1;
        for (int joint = 0; joint < pose.Joints.Length; joint++)
        {
            if (!hasChild[joint] && (head < 0 || pose.Joints[joint].Y > pose.Joints[head].Y))
            {
                head = joint;
            }
        }

        return head;
    }

    private void DrawLine(DrawingContext context, ShotLine line)
    {
        if (Project(line.From) is not { } from || Project(line.To) is not { } to)
        {
            return;
        }

        Color warp = ThemeColors.Find(this, "EditorCue2");
        IPen pen = TimelineDrawing.Pen(ThemeColors.Fade(warp, line.IsChosen ? 0.9 : 0.45), 1.4, dashed: true);
        context.DrawLine(pen, from.Point, to.Point);
    }

    private void DrawMark(DrawingContext context, ShotMark mark, bool used)
    {
        if (Project(mark.Position) is not { } at)
        {
            return;
        }

        Color accent = ThemeColors.Find(this, "EditorAccentBrush");
        Color muted = ThemeColors.Find(this, "EditorMutedTextBrush");
        Color warp = ThemeColors.Find(this, "EditorCue2");
        if (mark.Kind == ShotMarkKind.Stand)
        {
            DrawStand(context, mark, mark.IsChosen ? accent : warp);
            DrawChip(context, new AvaloniaPoint(at.Point.X + 18, at.Point.Y + 12), "Where", mark.Label, "", mark.IsChosen);
            return;
        }

        Color color = mark.IsChosen ? accent : muted;
        IPen ring = TimelineDrawing.Pen(color, 1.5);
        if (mark.Kind == ShotMarkKind.Reach)
        {
            color = mark.IsChosen ? accent : warp;
            ring = TimelineDrawing.Pen(color, 1.5);
            IBrush? fill = used ? TimelineDrawing.Brush(color) : null;
            context.DrawEllipse(fill, ring, at.Point, 7, 7);
        }
        else
        {
            context.DrawEllipse(null, ring, at.Point, 7, 7);
        }

        context.DrawLine(ring, new AvaloniaPoint(at.Point.X - 11, at.Point.Y), new AvaloniaPoint(at.Point.X + 11, at.Point.Y));
        context.DrawLine(ring, new AvaloniaPoint(at.Point.X, at.Point.Y - 11), new AvaloniaPoint(at.Point.X, at.Point.Y + 11));
        DrawChip(context, new AvaloniaPoint(at.Point.X + 18, at.Point.Y), "Crosshair", mark.Label, "", mark.IsChosen);
    }

    /// <summary>Where the stance stands the player: a ring on the ground round its feet and a tick from it the way it faces.</summary>
    private void DrawStand(DrawingContext context, ShotMark mark, Color color)
    {
        StreamGeometry ring = new();
        using (StreamGeometryContext shape = ring.Open())
        {
            for (int step = 0; step <= ArcSteps; step++)
            {
                float angle = MathF.Tau * step / ArcSteps;
                Vector3 offset = new(MathF.Cos(angle) * StandRadius, 0, MathF.Sin(angle) * StandRadius);
                if (Project(mark.Position + offset) is not { } at)
                {
                    return;
                }

                if (step == 0)
                {
                    shape.BeginFigure(at.Point, false);
                }
                else
                {
                    shape.LineTo(at.Point);
                }
            }

            shape.EndFigure(true);
        }

        IPen pen = TimelineDrawing.Pen(color, 1.5);
        context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(color, 0.12)), pen, ring);
        if (mark.Facing.LengthSquared() < 1e-6f)
        {
            return;
        }

        Vector3 facing = Vector3.Normalize(mark.Facing);
        Vector3 inner = mark.Position + (facing * StandRadius);
        Vector3 outer = mark.Position + (facing * StandRadius * 1.8f);
        if (Project(inner) is { } from && Project(outer) is { } to)
        {
            context.DrawLine(TimelineDrawing.Pen(color, 2), from.Point, to.Point);
        }
    }

    /// <summary>The ground a door's leaf sweeps as it opens: a thin arc about its hinge from the leaf shut to the way it opens.</summary>
    private void DrawSweep(DrawingContext context, ShotArc sweep)
    {
        float shut = MathF.Atan2(sweep.Shut.Z, sweep.Shut.X);
        float open = MathF.Atan2(sweep.Open.Z, sweep.Open.X);
        float turn = open - shut;
        if (turn > MathF.PI)
        {
            turn -= MathF.Tau;
        }
        else if (turn < -MathF.PI)
        {
            turn += MathF.Tau;
        }

        StreamGeometry arc = new();
        using (StreamGeometryContext shape = arc.Open())
        {
            for (int step = 0; step <= ArcSteps; step++)
            {
                float angle = shut + (turn * step / ArcSteps);
                Vector3 point = sweep.Pivot + new Vector3(MathF.Cos(angle) * sweep.Radius, 0, MathF.Sin(angle) * sweep.Radius);
                if (Project(point) is not { } at)
                {
                    return;
                }

                if (step == 0)
                {
                    shape.BeginFigure(at.Point, false);
                }
                else
                {
                    shape.LineTo(at.Point);
                }
            }

            shape.EndFigure(false);
        }

        Color muted = ThemeColors.Find(this, "EditorMutedTextBrush");
        context.DrawGeometry(null, TimelineDrawing.Pen(ThemeColors.Fade(muted, 0.7), 1), arc);
    }

    /// <summary>A reach falling short: a dashed line in the warning colour to the reach from where the limb's end gets to, with the metres.</summary>
    private void DrawShort(DrawingContext context, TimelineShot shot)
    {
        ShotMark? reach = shot.Marks.FirstOrDefault(static mark => mark.Kind == ShotMarkKind.Reach);
        ShotMark? stand = shot.Marks.FirstOrDefault(static mark => mark.Kind == ShotMarkKind.Stand);
        if (shot.Short < 0.005f || reach is null || stand is null)
        {
            return;
        }

        Vector3 back = new(stand.Position.X - reach.Position.X, 0, stand.Position.Z - reach.Position.Z);
        if (back.LengthSquared() < 1e-6f)
        {
            return;
        }

        Vector3 end = reach.Position + (Vector3.Normalize(back) * shot.Short);
        if (Project(end) is not { } from || Project(reach.Position) is not { } to)
        {
            return;
        }

        Color warning = ThemeColors.Find(this, "EditorWarningBrush");
        context.DrawLine(TimelineDrawing.Pen(warning, 1.5, dashed: true), from.Point, to.Point);
        context.DrawEllipse(TimelineDrawing.Brush(warning), null, from.Point, 2.5, 2.5);
        string metres = TimelineLabels.Metres(shot.Short);
        FormattedText text = TimelineDrawing.Text(metres, 11, warning, FontWeight.SemiBold);
        AvaloniaPoint middle = new((from.Point.X + to.Point.X) / 2, (from.Point.Y + to.Point.Y) / 2);
        context.DrawText(text, new AvaloniaPoint(middle.X - (text.Width / 2), middle.Y - text.Height - 4));
    }

    private void DrawFigureChip(DrawingContext context, ShotFigure figure)
    {
        int head = FindHead(figure.Pose);
        if (head < 0 || Project(figure.Pose.Joints[head]) is not { } top)
        {
            return;
        }

        double above = (HeadRadius * SizeOf(figure) * top.PixelsPerMetre) + 26;
        AvaloniaPoint anchor = new(top.Point.X - 60, top.Point.Y - above);
        DrawChip(context, anchor, "Person", figure.Binding, figure.Name, false);
    }

    private void DrawBoxChip(DrawingContext context, ShotBox box)
    {
        AvaloniaPoint? best = null;
        foreach (Vector3 corner in box.Corners)
        {
            if (Project(corner) is not { } at)
            {
                continue;
            }

            if (best is not { } kept || at.Point.Y - at.Point.X < kept.Y - kept.X)
            {
                best = at.Point;
            }
        }

        if (best is { } point)
        {
            DrawChip(context, new AvaloniaPoint(point.X + 14, point.Y + 10), box.Icon, box.Binding, box.Name, false);
        }
    }

    /// <summary>A chip on the stage: an icon, a name and a fainter detail, its left edge at the point and its middle at its height.</summary>
    private void DrawChip(DrawingContext context, AvaloniaPoint anchor, string? icon, string name, string detail, bool chosen)
    {
        Color panel = ThemeColors.Find(this, "EditorPanelBrush");
        Color line = ThemeColors.Find(this, "EditorLineBrush");
        Color text = ThemeColors.Find(this, "EditorTextBrush");
        Color muted = ThemeColors.Find(this, "EditorMutedTextBrush");
        Color accent = ThemeColors.Find(this, "EditorAccentBrush");
        FormattedText title = TimelineDrawing.Text(name, 11.5, chosen ? accent : text, FontWeight.SemiBold);
        FormattedText? faint = detail.Length > 0 ? TimelineDrawing.Text(detail, 11.5, muted) : null;
        double iconWidth = icon is null ? 0 : 16;
        double width = 16 + iconWidth + title.Width + (faint is null ? 0 : faint.Width + 6);
        Rect chip = new(anchor.X, anchor.Y - (ChipHeight / 2), width, ChipHeight);
        IPen border = TimelineDrawing.Pen(chosen ? accent : line, 1);
        context.DrawRectangle(TimelineDrawing.Brush(ThemeColors.Fade(panel, 0.94)), border, chip.Deflate(0.5), 4, 4);
        double x = chip.X + 8;
        if (LucideIcons.Find(icon) is { } geometry)
        {
            Matrix scale = Matrix.CreateScale(11 / 24.0, 11 / 24.0) * Matrix.CreateTranslation(x, chip.Y + 5.5);
            using (context.PushTransform(scale))
            {
                context.DrawGeometry(null, TimelineDrawing.Pen(chosen ? accent : muted, 2.2), geometry);
            }

            x += iconWidth;
        }

        context.DrawText(title, new AvaloniaPoint(x, chip.Y + ((ChipHeight - title.Height) / 2)));
        if (faint is not null)
        {
            context.DrawText(faint, new AvaloniaPoint(x + title.Width + 6, chip.Y + ((ChipHeight - faint.Height) / 2)));
        }
    }

    /// <summary>The world's axes as the view turns them, at the stage's top right: X red, Y green, Z blue, the nearest drawn last.</summary>
    private void DrawAxes(DrawingContext context, Rect bounds)
    {
        AvaloniaPoint origin = new(bounds.Width - 60, 92);
        (Vector3 Axis, string Brush)[] axes = [(Vector3.UnitX, "EditorAxisXBrush"), (Vector3.UnitY, "EditorAxisYBrush"), (Vector3.UnitZ, "EditorAxisZBrush")];
        IEnumerable<(Vector3 Seen, string Brush)> seen = axes.Select(axis => (Vector3.TransformNormal(axis.Axis, _view), axis.Brush)).OrderBy(static axis => axis.Item1.Z);
        Color line = ThemeColors.Find(this, "EditorMutedTextBrush");
        foreach ((Vector3 direction, string brush) in seen)
        {
            AvaloniaPoint tip = new(origin.X + (direction.X * AxisLength), origin.Y - (direction.Y * AxisLength));
            context.DrawLine(TimelineDrawing.Pen(ThemeColors.Fade(line, 0.8), 1.5), origin, tip);
            Color color = ThemeColors.Find(this, brush);
            context.DrawEllipse(TimelineDrawing.Brush(color), null, tip, 6.5, 6.5);
        }
    }

    /// <summary>The name of the actor's joint drawn nearest the point, within reach of it; null for none.</summary>
    private string? FindJoint(AvaloniaPoint at)
    {
        if (Shot?.Figures.FirstOrDefault(static figure => !figure.IsGhost) is not { } actor)
        {
            return null;
        }

        string? nearest = null;
        double best = PickReach;
        IReadOnlyList<Vector3> joints = actor.Pose.Joints;
        for (int index = 0; index < joints.Count && index < actor.JointNames.Count; index++)
        {
            if (Project(joints[index]) is not { } seen)
            {
                continue;
            }

            AvaloniaPoint offset = seen.Point - at;
            double apart = Math.Sqrt((offset.X * offset.X) + (offset.Y * offset.Y));
            if (apart < best)
            {
                best = apart;
                nearest = actor.JointNames[index];
            }
        }

        return nearest;
    }

    private static Vector3 Centre(ShotBox box)
    {
        Vector3 sum = Vector3.Zero;
        foreach (Vector3 corner in box.Corners)
        {
            sum += corner;
        }

        return sum / box.Corners.Length;
    }
}
