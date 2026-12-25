using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Elements.Controls;
using Straylight.Framework.Elements.Drawings;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Painting.Outlines;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>
/// Puts the elements on a paint list, each over those before it, and remembers where they were put for the pointer. What only moves is
/// moved on the list as it is.
/// </summary>
internal sealed class ElementPainter
{
    // How long a glitch that comes in bursts goes on each time.
    private const float BurstSeconds = 0.35f;

    private readonly ElementTree _tree;
    private readonly ElementStyler _styler;
    private readonly ViewLibrary _library;
    private readonly PaintList _list;
    private GroupRow[] _groups = new GroupRow[16];
    private ClipRow[] _clips = new ClipRow[8];
    private WarpRow[] _warps = new WarpRow[2];
    private int _groupCount;
    private int _clipCount;
    private int _warpCount;

    public HitRow[] Hits = new HitRow[64];

    /// <summary>The ripples that run.</summary>
    public readonly RippleTable Ripples;

    /// <summary>The elements painted that hold the focus, the one in front last.</summary>
    public readonly List<int> Holders = new List<int>();

    public ElementPainter(ElementTree tree, ElementStyler styler, ViewLibrary library, PaintList list)
    {
        _tree = tree;
        _styler = styler;
        _library = library;
        _list = list;
        Ripples = new RippleTable(tree, list);
    }

    /// <summary>The elements that stop the pointer, the one in front last.</summary>
    public int HitCount { get; private set; }

    /// <summary>The part of the target where glitches and ripples move things now.</summary>
    public PaintArea Live
    {
        get
        {
            PaintArea live = PaintArea.None;
            for (int i = 0; i < _warpCount; i++)
            {
                ref WarpRow row = ref _warps[i];
                if (row.IsOn)
                {
                    Vector2 least;
                    Vector2 most;
                    GetBounds(row.Group, row.Least, row.Most - row.Least, out least, out most);
                    Vector2 room = new Vector2(_list.GetWarpRoom(i));
                    PaintArea area = PaintArea.Cover(least - room, most + room);
                    live = PaintArea.Join(live, area);
                }
            }

            return live;
        }
    }

    /// <summary>Goes on to the list's time: ripples end, and glitches that come in bursts begin and end.</summary>
    public void Advance()
    {
        Ripples.Advance();
        bool isOther = false;
        for (int i = 0; i < _warpCount; i++)
        {
            isOther |= !_warps[i].IsRipple && IsBursting(_warps[i]) != _warps[i].IsOn;
        }

        if (isOther)
        {
            SetWarps();
        }
    }

    public void Begin()
    {
        _list.Clear();
        _tree.Paintings++;
        _groupCount = 0;
        _clipCount = 0;
        _warpCount = 0;
        HitCount = 0;
        Holders.Clear();
    }

    /// <summary>Paints a view's outermost element and all in it, at a place on the target, and returns the row of that place.</summary>
    public int Paint(int root, in Matrix3x2 place, float opacity)
    {
        PaintContext context = default;
        context.Clip = PaintList.None;
        context.Warp = PaintList.None;
        context.Row = AddGroup(ElementTree.None, null, 0, ElementTree.None, default, default, place, opacity, context);
        context.Group = _groups[context.Row].Group;
        context.Color = PaintColor.White;
        PaintNode(root, context);
        return context.Row;
    }

    /// <summary>Gives a view painted before, by the row its place had, another place.</summary>
    public void SetPlace(int row, in Matrix3x2 place, float opacity)
    {
        _groups[row].Place = place;
        _groups[row].Opacity = opacity;
    }

    /// <summary>Puts every group where its element's style and those around it have it now, without painting anything again.</summary>
    public void Move()
    {
        for (int i = 0; i < _groupCount; i++)
        {
            ref GroupRow row = ref _groups[i];
            if (row.Around != ElementTree.None)
            {
                FindPlace(ref row, _groups[row.Around]);
            }

            _list.SetGroup(row.Group, row.Place, row.Opacity, row.Clip, row.IsStill);
        }

        for (int i = 0; i < _clipCount; i++)
        {
            ref ClipRow clip = ref _clips[i];
            ref GroupRow around = ref _groups[clip.Group];
            if (clip.IsCut)
            {
                _list.SetCut(i, around.Place, clip.Position, clip.Size, clip.Cut);
            }
            else
            {
                _list.SetClip(i, around.Place, clip.Position, clip.Size, clip.Corners, around.IsStill);
            }
        }

        SetWarps();
    }

    /// <summary>The element in front at a point of the target, or none.</summary>
    public int FindHit(Vector2 point)
    {
        int row = ElementTree.None;
        Vector2 at = Vector2.Zero;
        for (int i = HitCount - 1; i >= 0; i--)
        {
            ref HitRow hit = ref Hits[i];
            if (hit.Group != row)
            {
                // Those side by side are most often in one group.
                row = hit.Group;
                at = ToGroup(row, point);
            }

            Vector2 inside = at - hit.Position;
            if (inside.X >= 0 && inside.Y >= 0 && inside.X < hit.Size.X && inside.Y < hit.Size.Y && !IsCutOff(hit.Clip, point))
            {
                int node = _tree.Find(hit.Element);
                if (node != ElementTree.None)
                {
                    return node;
                }
            }
        }

        return ElementTree.None;
    }

    /// <summary>The box on the target around where a hit was painted.</summary>
    public void GetBounds(in HitRow hit, out Vector2 least, out Vector2 most)
    {
        GetBounds(hit.Group, hit.Position, hit.Size, out least, out most);
    }

    /// <summary>The box on the target round a box of a group, and how large it is there along its own sides.</summary>
    public Vector2 GetBounds(int group, Vector2 position, Vector2 size, out Vector2 least, out Vector2 most)
    {
        ref Matrix3x2 place = ref _groups[group].Place;
        Vector2 corner = Vector2.Transform(position, place);
        Vector2 across = Vector2.TransformNormal(new Vector2(size.X, 0), place);
        Vector2 down = Vector2.TransformNormal(new Vector2(0, size.Y), place);
        least = corner + Vector2.Min(across, Vector2.Zero) + Vector2.Min(down, Vector2.Zero);
        most = corner + Vector2.Max(across, Vector2.Zero) + Vector2.Max(down, Vector2.Zero);
        return new Vector2(across.Length(), down.Length());
    }

    /// <summary>The box on the target around where an element was painted; false when it is not in the picture.</summary>
    public bool TryFindBounds(int node, out Vector2 least, out Vector2 most)
    {
        least = Vector2.Zero;
        most = Vector2.Zero;
        if (!_tree.IsPainted(node))
        {
            return false;
        }

        Vector2 position = FindPosition(node);
        GetBounds(_tree.Groups[node], position, _tree.Sizes[node], out least, out most);
        return true;
    }

    /// <summary>A point of the target in an element's units, from its own corner; false when it is not in the picture.</summary>
    public bool TryFindInside(int node, Vector2 point, out Vector2 at)
    {
        at = Vector2.Zero;
        if (!_tree.IsPainted(node))
        {
            return false;
        }

        at = ToGroup(_tree.Groups[node], point) - FindPosition(node);
        return true;
    }

    /// <summary>Whether an element shows at a point of the target: it lies there, and nothing around it cuts it off or lets it fade away.</summary>
    public bool IsAt(int node, Vector2 point)
    {
        Vector2 at;
        if (!TryFindInside(node, point, out at))
        {
            return false;
        }

        ref GroupRow group = ref _groups[_tree.Groups[node]];
        Vector2 size = _tree.Sizes[node];
        return at.X >= 0 && at.Y >= 0 && at.X < size.X && at.Y < size.Y && group.Opacity > 0 && !IsCutOff(group.Clip, point);
    }

    /// <summary>A point of the target among a group's own units.</summary>
    public Vector2 ToGroup(int row, Vector2 point)
    {
        Matrix3x2 back;
        if (!Matrix3x2.Invert(_groups[row].Place, out back))
        {
            return new Vector2(float.NaN);
        }

        return Vector2.Transform(point, back);
    }

    /// <summary>The place a group's units have on the target.</summary>
    public Matrix3x2 GetPlace(int row)
    {
        return _groups[row].Place;
    }

    // Where an element lies among its group's units; an Each has no place of its own.
    private Vector2 FindPosition(int node)
    {
        Vector2 position = Vector2.Zero;
        while (node != ElementTree.None)
        {
            if (_tree.Plans[node].Type != ElementType.Each)
            {
                position += _tree.Positions[node];
            }

            node = _tree.Parents[node];
        }

        return position;
    }

    private bool IsIn(int group, Vector2 position, Vector2 size, Vector2 point)
    {
        Vector2 at = ToGroup(group, point) - position;
        return at.X >= 0 && at.Y >= 0 && at.X < size.X && at.Y < size.Y;
    }

    private bool IsCutOff(int clip, Vector2 point)
    {
        while (clip != PaintList.None)
        {
            ref ClipRow row = ref _clips[clip];
            if (!row.IsCut && !IsIn(row.Group, row.Position, row.Size, point))
            {
                return true;
            }

            clip = row.Inside;
        }

        return false;
    }

    private void PaintNode(int node, PaintContext context)
    {
        PlanNode plan = _tree.Plans[node];
        if (plan.Type == ElementType.Each)
        {
            PaintInside(node, context);
            return;
        }

        if ((plan.Watched & ElementStates.New) != 0 && _tree.PaintedIn[node] < _tree.Paintings - 1)
        {
            _styler.Greet(node);
        }

        int style = _tree.StyleOf[node];
        ref LookStyle look = ref _tree.Styles.Looks[style];
        if (look.IsHidden || !_tree.Styles.Layouts[style].IsVisible)
        {
            return;
        }

        ref WordStyle words = ref _tree.Styles.Words[style];
        if (words.HasColor)
        {
            context.Color = words.Color;
        }

        Vector2 position = context.Origin + _tree.Positions[node];
        Vector2 size = _tree.Sizes[node];
        context.Origin = position;
        _tree.PaintedIn[node] = _tree.Paintings;
        if (plan.Part == ElementPartType.Thumb)
        {
            // Its control moves it, whatever moves it besides.
            ActingControl control = _tree.GetActing(node - plan.Local + plan.PartOf);
            context.Row = AddGroup(ElementTree.None, control, ActingControl.Thumb, context.Row, position, size, default, 1, context);
            context.Group = _groups[context.Row].Group;
        }

        ElementFlags flags = _tree.Flags[node] & ~ElementFlags.Grouped;
        if (plan.IsMover || look.IsMoved)
        {
            flags |= ElementFlags.Grouped;
            context.Row = AddGroup(node, null, 0, context.Row, position, size, default, 1, context);
            context.Group = _groups[context.Row].Group;
        }

        if (!look.Cut.IsWhole)
        {
            context.Clip = AddCut(context, position, size, look.Cut);
            context.Row = AddGroup(ElementTree.None, null, 0, context.Row, default, default, default, 1, context);
            context.Group = _groups[context.Row].Group;
        }

        AddWarps(node, look, ref context, position, size);
        if (context.Warp != PaintList.None)
        {
            Grow(context, position, size, look.Glow);
        }

        _tree.Flags[node] = flags;
        _tree.Groups[node] = context.Row;
        if ((flags & ElementFlags.HoldsFocus) != 0)
        {
            Holders.Add(node);
        }

        context.IsThrough |= look.Hits == StyleHitsType.None;
        if (!context.IsThrough && StopsPointer(plan, look, flags))
        {
            AddHit(node, context, position, size);
        }

        switch (plan.Type)
        {
            case ElementType.Text:
                PaintBox(look, context, position, size, false);
                PaintText(node, style, context, position, size);
                return;
            case ElementType.Icon:
                PaintBox(look, context, position, size, false);
                PaintIcon(node, style, context, position, size);
                return;
            case ElementType.Shape:
                PaintShape(node, look, context, position);
                return;
            case ElementType.Picture:
                PaintPicture(node, look, context, position, size);
                return;
            case ElementType.Stage:
                PaintStage(node, look, context, position, size);
                return;
            default:
                PaintBox(look, context, position, size, true);
                break;
        }

        if (_tree.Firsts[node] == ElementTree.None)
        {
            return;
        }

        ActingControl? acting = null;
        if (plan.IsActing)
        {
            acting = _tree.GetActing(node);
        }

        if (look.IsClipped || (acting != null && acting.IsCut))
        {
            Vector2 cutAt = position;
            Vector2 cutSize = size;
            PaintCorners corners = look.Corners;
            if (acting != null)
            {
                acting.FitCut(ref cutAt, ref cutSize, ref corners);
            }

            context.Clip = AddClip(context, cutAt, cutSize, corners);

            // What is cut off is in a group of its own, as a group is cut off as one.
            context.Row = AddGroup(ElementTree.None, null, 0, context.Row, default, default, default, 1, context);
            context.Group = _groups[context.Row].Group;
        }

        if (acting != null)
        {
            PaintMoved(node, acting, context, position, size);
            return;
        }

        PaintInside(node, context);
    }

    // What a control moves is in a group for each way it moves it.
    private void PaintMoved(int node, ActingControl control, in PaintContext context, Vector2 position, Vector2 size)
    {
        PaintContext moved = context;
        int last = ActingControl.InPlace;
        for (int child = _tree.Firsts[node]; child != ElementTree.None; child = _tree.Nexts[child])
        {
            int group = control.FindGroup(child);
            if (group == ActingControl.NotShown)
            {
                continue;
            }

            if (group != last)
            {
                last = group;
                moved = context;
                if (group != ActingControl.InPlace)
                {
                    moved.Row = AddGroup(ElementTree.None, control, group, context.Row, position, size, default, 1, context);
                    moved.Group = _groups[moved.Row].Group;
                    moved.IsThrough |= group == ActingControl.Leaving;
                }
            }

            PaintNode(child, moved);
        }
    }

    private void PaintInside(int node, in PaintContext context)
    {
        int child = _tree.Firsts[node];
        while (child != ElementTree.None)
        {
            PaintNode(child, context);
            child = _tree.Nexts[child];
        }
    }

    private static bool StopsPointer(PlanNode plan, in LookStyle look, ElementFlags flags)
    {
        if (look.Hits == StyleHitsType.All || plan.IsControl || plan.TakesPointer || (flags & ElementFlags.Focusable) != 0)
        {
            return true;
        }

        return look.FillData != null || look.Fill.Alpha > 0;
    }

    // The box behind what an element shows; the glow of one that shows letters or a sign is theirs.
    private void PaintBox(in LookStyle look, in PaintContext context, Vector2 position, Vector2 size, bool glows)
    {
        bool hasLine = look.Line.Alpha > 0 && !look.LineWidths.IsZero;
        PaintBox box = new PaintBox(position, size, GetFill(look, context));
        box.Corners = look.Corners;
        if (hasLine)
        {
            box.Line = GetLine(look, context);
            box.LineWidths = look.LineWidths;
        }

        if (look.FillData != null)
        {
            box.FillEntry = AddFill(look.FillData, size);
        }

        PaintGlow glow = GetGlow(look, context);
        bool hasGlow = glows && glow.Color.Alpha > 0;
        if (hasGlow && !glow.IsInside)
        {
            _list.AddGlow(context.Group, box, glow);
        }

        if (hasLine || box.FillEntry != PaintList.None || box.Fill.Alpha > 0)
        {
            _list.AddBox(context.Group, box);
        }

        if (hasGlow && glow.IsInside)
        {
            _list.AddGlow(context.Group, box, glow);
        }
    }

    private static PaintGlow GetGlow(in LookStyle look, in PaintContext context)
    {
        PaintGlow glow = look.Glow;
        if (look.IsGlowOfText)
        {
            glow.Color = context.Color.Fade(glow.Color.Alpha / 255f);
        }

        return glow;
    }

    private static PaintColor GetFill(in LookStyle look, in PaintContext context)
    {
        if (look.IsFillOfText)
        {
            return context.Color.Fade(look.Fill.Alpha / 255f);
        }

        return look.Fill;
    }

    private static PaintColor GetLine(in LookStyle look, in PaintContext context)
    {
        if (look.IsLineOfText)
        {
            return context.Color.Fade(look.Line.Alpha / 255f);
        }

        return look.Line;
    }

    private int AddFill(object data, Vector2 size)
    {
        StyleGradient? gradient = data as StyleGradient;
        if (gradient != null)
        {
            PaintGradient fill = default;
            fill.IsRound = gradient.IsRound;
            fill.Start = new Vector2(gradient.StartX, gradient.StartY);
            fill.End = new Vector2(gradient.EndX, gradient.EndY);
            fill.Color0 = new PaintColor(gradient.Colors[0]);
            fill.Color1 = new PaintColor(gradient.Colors[1]);
            fill.Color2 = new PaintColor(gradient.Colors[2]);
            fill.Color3 = new PaintColor(gradient.Colors[3]);
            fill.Stops = new Vector4(gradient.Stops);
            return _list.AddGradient(fill);
        }

        StylePattern? repeated = data as StylePattern;
        if (repeated != null)
        {
            PaintPattern pattern = default;
            pattern.Type = repeated.Type;
            pattern.Turn = repeated.Turn;
            pattern.Cell = repeated.Cell;
            pattern.Width = repeated.Width;
            pattern.Color = new PaintColor(repeated.Color);
            pattern.Behind = new PaintColor(repeated.Behind);
            return _list.AddPattern(pattern, size);
        }

        StylePicture tiled = (StylePicture)data;
        PaintPicture picture;
        Vector2 itsSize;
        if (!_library.FindPicture(tiled.Path, tiled.TileWidth > 0, out picture, out itsSize))
        {
            return PaintList.None;
        }

        if (tiled.TileWidth > 0)
        {
            picture.End = size / new Vector2(tiled.TileWidth, tiled.TileHeight);
        }

        picture.Tint = picture.Tint.Fade(tiled.Opacity);
        return _list.AddPicture(picture);
    }

    private void PaintText(int node, int style, in PaintContext context, Vector2 position, Vector2 size)
    {
        ref LayoutStyle layout = ref _tree.Styles.Layouts[style];
        Vector2 inside = position + new Vector2(layout.Padding.Left, layout.Padding.Top);
        float width = size.X - layout.Padding.Left - layout.Padding.Right;
        PaintGlow glow = GetGlow(_tree.Styles.Looks[style], context);
        if (glow.Color.Alpha > 0)
        {
            _tree.Texts.PaintGlow(_tree.Rows[node], _list, _library.Outlines, context.Group, inside, width, glow);
        }

        _tree.Texts.Paint(_tree.Rows[node], _list, context.Group, inside, width, context.Color);
    }

    // As large as fits in its box, in the middle.
    private void PaintIcon(int node, int style, in PaintContext context, Vector2 position, Vector2 size)
    {
        Icon? icon = _tree.Drawings.Rows[_tree.Rows[node]].Source as Icon;
        if (icon == null)
        {
            return;
        }

        ref LayoutStyle layout = ref _tree.Styles.Layouts[style];
        Vector2 start = position + new Vector2(layout.Padding.Left, layout.Padding.Top);
        Vector2 room = position + size - new Vector2(layout.Padding.Right, layout.Padding.Bottom) - start;
        float side = MathF.Min(room.X, room.Y);
        Vector2 at = start + ((room - new Vector2(side)) * 0.5f);
        int outline = _library.Icons.GetOutline(icon);
        Vector2 scale = new Vector2(side / icon.Box);
        PaintGlow glow = GetGlow(_tree.Styles.Looks[style], context);
        AddGlow(context.Group, outline, at, scale, glow);
        _list.AddOutline(context.Group, outline, at, scale, context.Color, false, false);
    }

    private void PaintShape(int node, in LookStyle look, in PaintContext context, Vector2 position)
    {
        ShapePath? shape = _tree.Drawings.Rows[_tree.Rows[node]].Source as ShapePath;
        if (shape == null)
        {
            return;
        }

        float width = look.LineWidths.Top;
        bool hasLine = width > 0 && look.Line.Alpha > 0;
        PaintColor fill = GetFill(look, context);
        if (!hasLine && fill.Alpha == 0)
        {
            // One that says neither is a sign, in the colour of the words.
            fill = context.Color;
        }

        PaintGlow glow = GetGlow(look, context);
        if (fill.Alpha > 0)
        {
            AddGlow(context.Group, shape.Outline, position, Vector2.One, glow);
            _list.AddOutline(context.Group, shape.Outline, position, Vector2.One, fill, false, false);
        }

        if (hasLine)
        {
            Stroke stroke = new Stroke(width, (LineEndType)look.LineEnds, (LineJoinType)look.LineJoins);
            int line = _library.Shapes.GetLine(shape, stroke);
            PaintColor color = GetLine(look, context);
            if (fill.Alpha == 0)
            {
                AddGlow(context.Group, line, position, Vector2.One, glow);
            }

            _list.AddOutline(context.Group, line, position, Vector2.One, color, false, false);
        }
    }

    private void AddGlow(int group, int outline, Vector2 position, Vector2 scale, in PaintGlow glow)
    {
        if (glow.Color.Alpha > 0)
        {
            int curves = _library.Outlines.FindCurves(outline);
            _list.AddOutlineGlow(group, curves, position, scale, glow, false, false);
        }
    }

    private void PaintPicture(int node, in LookStyle look, in PaintContext context, Vector2 position, Vector2 size)
    {
        object? source = _tree.Drawings.Rows[_tree.Rows[node]].Source;
        PaintPicture picture = default;
        Vector2 itsSize = Vector2.Zero;
        if (source == null || !_library.FindPicture(source, false, out picture, out itsSize) || itsSize.X <= 0 || itsSize.Y <= 0)
        {
            PaintBox(look, context, position, size, true);
            return;
        }

        PaintBox box = new PaintBox(position, size, PaintColor.Clear);
        if (look.Fit != StyleFitType.Stretch)
        {
            Vector2 scale = size / itsSize;
            if (look.Fit == StyleFitType.Whole)
            {
                PaintBox(look, context, position, size, true);
                box.Size = itsSize * MathF.Min(scale.X, scale.Y);
                box.Position = position + ((size - box.Size) * 0.5f);
            }
            else
            {
                // The part of it that shows, its middle in the box's.
                Vector2 part = scale / MathF.Max(scale.X, scale.Y);
                Vector2 way = picture.End - picture.Start;
                picture.Start += way * (Vector2.One - part) * 0.5f;
                picture.End = picture.Start + (way * part);
            }
        }

        box.FillEntry = _list.AddPicture(picture);
        if (look.Fit != StyleFitType.Whole)
        {
            box.Corners = look.Corners;
            box.Line = GetLine(look, context);
            box.LineWidths = look.LineWidths;
            PaintGlow glow = GetGlow(look, context);
            if (glow.Color.Alpha > 0)
            {
                _list.AddGlow(context.Group, box, glow);
            }
        }

        _list.AddBox(context.Group, box);
    }

    private void PaintStage(int node, in LookStyle look, in PaintContext context, Vector2 position, Vector2 size)
    {
        PaintBox(look, context, position, size, true);
        StageControl stage = (StageControl)_tree.GetActing(node);
        stage.Row = context.Row;
        stage.Position = position;
        PaintPicture picture;
        if (!stage.Find(out picture))
        {
            return;
        }

        PaintBox box = new PaintBox(position, size, PaintColor.Clear);
        box.Corners = look.Corners;
        box.FillEntry = _list.AddPicture(picture);
        _list.AddBox(context.Group, box);
    }

    private int AddGroup(int node, ActingControl? control, int part, int around, Vector2 position, Vector2 size, in Matrix3x2 place, float opacity, in PaintContext context)
    {
        if (_groupCount == _groups.Length)
        {
            Array.Resize(ref _groups, _groupCount * 2);
        }

        int row = _groupCount;
        _groupCount++;
        ref GroupRow made = ref _groups[row];
        made.Node = node;
        made.Control = control;
        made.Part = part;
        made.Around = around;
        made.Position = position;
        made.Size = size;
        made.Place = place;
        made.Opacity = opacity;
        made.Clip = context.Clip;
        made.IsStill = true;
        if (around != ElementTree.None)
        {
            FindPlace(ref made, _groups[around]);
        }

        made.Group = _list.AddGroup(made.Place, made.Opacity, made.Clip, made.IsStill);
        if (context.Warp != PaintList.None)
        {
            _list.SetWarp(made.Group, context.Warp);
        }

        return row;
    }

    // What an element's glitch and the ripple that runs over it move is in a group of its own.
    private void AddWarps(int node, in LookStyle look, ref PaintContext context, Vector2 position, Vector2 size)
    {
        PaintRipple ripple;
        bool hasRipple = Ripples.TryFind(node, position, size, out ripple);
        if (look.Glitch.IsNone && !hasRipple)
        {
            return;
        }

        if (!look.Glitch.IsNone)
        {
            ref WarpRow row = ref AddWarpRow(context, position);
            row.Glitch = look.Glitch;
            row.Every = look.GlitchEvery;
            context.Warp = _list.AddGlitch(_groups[context.Row].Place, position, default, context.Clip, context.Warp);
            SetWarp(context.Warp);
        }

        if (hasRipple)
        {
            ref WarpRow row = ref AddWarpRow(context, position);
            row.Ripple = ripple;
            row.IsRipple = true;
            row.IsOn = true;
            context.Warp = _list.AddRipple(_groups[context.Row].Place, ripple, context.Clip, context.Warp);
        }

        context.Row = AddGroup(ElementTree.None, null, 0, context.Row, default, default, default, 1, context);
        context.Group = _groups[context.Row].Group;
    }

    private ref WarpRow AddWarpRow(in PaintContext context, Vector2 position)
    {
        if (_warpCount == _warps.Length)
        {
            Array.Resize(ref _warps, _warpCount * 2);
        }

        ref WarpRow row = ref _warps[_warpCount];
        row = default;
        row.Group = context.Row;
        row.Position = position;
        row.Around = context.Warp;
        row.Least = new Vector2(float.PositiveInfinity);
        row.Most = new Vector2(float.NegativeInfinity);
        _warpCount++;
        return ref row;
    }

    private void SetWarps()
    {
        for (int i = 0; i < _warpCount; i++)
        {
            SetWarp(i);
        }
    }

    // Puts a warp where its group is now, moving nothing between a glitch's bursts.
    private void SetWarp(int warp)
    {
        ref WarpRow row = ref _warps[warp];
        ref Matrix3x2 place = ref _groups[row.Group].Place;
        if (row.IsRipple)
        {
            _list.SetRipple(warp, place, row.Ripple);
            return;
        }

        row.IsOn = IsBursting(row);
        PaintGlitch glitch = default;
        if (row.IsOn)
        {
            glitch = row.Glitch;
        }

        _list.SetGlitch(warp, place, row.Position, glitch);
    }

    private bool IsBursting(in WarpRow row)
    {
        return row.Every <= 0 || _list.Seconds % row.Every < BurstSeconds;
    }

    // Counts an element's box to what the warps around it move.
    private void Grow(in PaintContext context, Vector2 position, Vector2 size, in PaintGlow glow)
    {
        Vector2 reach = Vector2.Zero;
        if (glow.Color.Alpha > 0 && !glow.IsInside)
        {
            reach = new Vector2(glow.Reach) + Vector2.Abs(glow.Offset);
        }

        Vector2 least;
        Vector2 most;
        GetBounds(context.Row, position - reach, size + (reach * 2), out least, out most);
        int warp = context.Warp;
        while (warp != PaintList.None)
        {
            // Back among the units of the warp's own group, whichever way it is turned.
            ref WarpRow row = ref _warps[warp];
            Vector2 corner = ToGroup(row.Group, least);
            Vector2 across = ToGroup(row.Group, new Vector2(most.X, least.Y));
            Vector2 down = ToGroup(row.Group, new Vector2(least.X, most.Y));
            Vector2 other = ToGroup(row.Group, most);
            row.Least = Vector2.Min(row.Least, Vector2.Min(Vector2.Min(corner, across), Vector2.Min(down, other)));
            row.Most = Vector2.Max(row.Most, Vector2.Max(Vector2.Max(corner, across), Vector2.Max(down, other)));
            warp = row.Around;
        }
    }

    // What an element's style says of its place, over the place of what it lies in.
    private void FindPlace(ref GroupRow row, in GroupRow around)
    {
        if (row.Node == ElementTree.None)
        {
            row.Opacity = around.Opacity;
            row.Place = around.Place;
            row.IsStill = around.IsStill;
            if (row.Control != null)
            {
                Matrix3x2 inside = row.Control.FindPlace(row.Part);
                row.Place = Matrix3x2.CreateTranslation(-row.Position) * inside * Matrix3x2.CreateTranslation(row.Position) * around.Place;
                row.IsStill &= !row.Control.IsMoving;
            }

            return;
        }

        // What stays where it is for more than this picture stands on whole pixels.
        row.IsStill = around.IsStill && (_tree.Flags[row.Node] & ElementFlags.InMotion) == 0;
        ref LookStyle look = ref _tree.Styles.Looks[_tree.StyleOf[row.Node]];
        row.Opacity = around.Opacity * look.Opacity;
        if (look.Scale == Vector2.One && look.Turn == 0)
        {
            row.Place = Matrix3x2.CreateTranslation(look.Offset) * around.Place;
        }
        else
        {
            Vector2 pivot = row.Position + (row.Size * look.Origin);
            Matrix3x2 grown = Matrix3x2.CreateTranslation(-pivot) * Matrix3x2.CreateScale(look.Scale);
            Matrix3x2 turned = grown * Matrix3x2.CreateRotation(look.Turn * (MathF.PI / 180));
            row.Place = turned * Matrix3x2.CreateTranslation(pivot + look.Offset) * around.Place;
        }
    }

    private int AddClip(in PaintContext context, Vector2 position, Vector2 size, in PaintCorners corners)
    {
        ref ClipRow row = ref AddClipRow(context, position, size);
        row.Corners = corners;
        ref GroupRow around = ref _groups[context.Row];
        return _list.AddClip(around.Place, position, size, corners, context.Clip, around.IsStill);
    }

    private int AddCut(in PaintContext context, Vector2 position, Vector2 size, in PaintCut cut)
    {
        ref ClipRow row = ref AddClipRow(context, position, size);
        row.Cut = cut;
        row.IsCut = true;
        return _list.AddCut(_groups[context.Row].Place, position, size, cut, context.Clip);
    }

    private ref ClipRow AddClipRow(in PaintContext context, Vector2 position, Vector2 size)
    {
        if (_clipCount == _clips.Length)
        {
            Array.Resize(ref _clips, _clipCount * 2);
        }

        ref ClipRow row = ref _clips[_clipCount];
        row = default;
        row.Group = context.Row;
        row.Position = position;
        row.Size = size;
        row.Inside = context.Clip;
        _clipCount++;
        return ref row;
    }

    private void AddHit(int node, in PaintContext context, Vector2 position, Vector2 size)
    {
        if (HitCount == Hits.Length)
        {
            Array.Resize(ref Hits, HitCount * 2);
        }

        ref HitRow hit = ref Hits[HitCount];
        hit.Element = _tree.GetHandle(node);
        hit.Group = context.Row;
        hit.Clip = context.Clip;
        hit.Position = position;
        hit.Size = size;
        HitCount++;
    }
}
